using System.Text;
using System.Text.Json;
using Theseus.Model.Diagnostics;

namespace Theseus.Model.Persistence;

/// <summary>
/// The one append-only log: a file of one JSON object per line, appended and rewritten only to shorten it. Appends are serialised in
/// this process and share the file with everyone else, giving way briefly to whoever holds it; a line cut off by a
/// crash is ended before the next is written, so it costs one record and not two. A line this build cannot read is
/// skipped rather than failing the file, and a write that fails in the end is logged rather than thrown, because losing
/// one record must not stop the work it records.
/// </summary>
/// <typeparam name="T">What each line holds; <see cref="JsonElement"/> for a log of more than one shape.</typeparam>
public sealed class JsonLinesLog<T> : IDeferredWrite
{
    private const int Attempts = 4;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(50);
    private static readonly UTF8Encoding Encoding = new(encoderShouldEmitUTF8Identifier: false);

    private readonly Lock _gate = new();
    private readonly Lock _appending = new();
    private readonly Lock _queueing = new();
    private readonly Queue<WaitingLines> _waiting = [];
    private int _appended;
    private (FileStamp Stamp, IReadOnlyList<string> Lines)? _lines;
    private (FileStamp Stamp, IReadOnlyList<T> Records)? _records;

    private readonly bool _onlyWriter;

    /// <summary>
    /// Creates a log over a path. When this process is its <paramref name="onlyWriter"/>, the file is read once and then
    /// kept in memory with each append, so a read waits for no disk.
    /// </summary>
    public JsonLinesLog(string filePath, bool onlyWriter = false)
    {
        FilePath = filePath;
        _onlyWriter = onlyWriter;
        Saves = new SavesInTurn(this);
    }

    /// <summary>Writes each append after the one before it; a read gives those still waiting too.</summary>
    public SavesInTurn Saves { get; }

    /// <summary>Where the file is.</summary>
    public string FilePath { get; }

    /// <summary>Adds records to the end of the file; whether they were written.</summary>
    public bool Append(params IReadOnlyList<T> records)
    {
        ArgumentNullException.ThrowIfNull(records);

        return AppendLines(records);
    }

    /// <summary>Adds records of another shape the same file holds, such as endings beside their runs; whether they were written.</summary>
    public bool AppendOther<TOther>(IReadOnlyList<TOther> records)
    {
        ArgumentNullException.ThrowIfNull(records);

        return AppendLines(records);
    }

    /// <summary>Writes the file afresh with only these records; when that fails it keeps every line it had.</summary>
    public void Shorten(IReadOnlyList<T> records)
    {
        lock (_appending)
        {
            WriteWaiting();
            Rewrite(records);
        }
    }

    private void Rewrite(IReadOnlyList<T> records)
    {
        lock (_gate)
        {
            _lines = null;
            _records = null;

            try
            {
                AtomicFile.WriteAllText(FilePath, string.Concat(records.Select(record => JsonSerializer.Serialize(record, TheseusJson.Compact) + "\n")), keepsReplaced: false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                TheseusLog.Warning(exception, "Could not shorten {Path}", FilePath);
            }
        }
    }

    /// <summary>Every record in the file that can be read, in the order written.</summary>
    public IReadOnlyList<T> Read() => WithWaiting(ReadWritten, Parse);

    private IReadOnlyList<T> ReadWritten()
    {
        lock (_gate)
        {
            if (_onlyWriter && _records is { } kept)
            {
                return kept.Records;
            }
        }

        FileStamp stamp = AtomicFile.Stamp(FilePath);

        lock (_gate)
        {
            if (_records is { } cached && cached.Stamp == stamp)
            {
                return cached.Records;
            }
        }

        IReadOnlyList<string> lines = LinesWritten();
        IReadOnlyList<T> records = Parse(lines);

        lock (_gate)
        {
            // Another thread may have read the file since, when these lines are from a read that failed.
            _records = ReferenceEquals(_lines?.Lines, lines) ? (stamp, records) : null;
        }

        return records;
    }

    private List<T> Parse(IReadOnlyList<string> lines)
    {
        List<T> records = [];

        foreach (string line in lines)
        {
            try
            {
                if (JsonSerializer.Deserialize<T>(line, TheseusJson.Compact) is { } record)
                {
                    records.Add(record);
                }
            }
            catch (JsonException exception)
            {
                TheseusLog.Debug("Skipped a line of {Path} that could not be read: {Reason}", FilePath, exception.Message);
            }
        }

        return records;
    }

    /// <summary>Every non-empty line of the file, trimmed, in the order written, for a log that holds more than one shape.</summary>
    public IReadOnlyList<string> Lines() => WithWaiting(LinesWritten, lines => lines);

    private IReadOnlyList<TLine> WithWaiting<TLine>(Func<IReadOnlyList<TLine>> readWritten, Func<IReadOnlyList<string>, IReadOnlyList<TLine>> parse)
    {
        while (true)
        {
            int appended = Volatile.Read(ref _appended);
            IReadOnlyList<TLine> written = readWritten();

            lock (_queueing)
            {
                // An append that landed meanwhile may be missing from both, or in both.
                if (_appended == appended)
                {
                    return _waiting.Count == 0 ? written : [.. written, .. parse([.. _waiting.SelectMany(each => LinesOf(each.Text))])];
                }
            }
        }
    }

    private static IEnumerable<string> LinesOf(string text) => text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0);

    private IReadOnlyList<string> LinesWritten()
    {
        lock (_gate)
        {
            if (_onlyWriter && _lines is { } kept)
            {
                return kept.Lines;
            }

            FileStamp stamp = AtomicFile.Stamp(FilePath);

            if (_lines is { } cached && cached.Stamp == stamp)
            {
                return cached.Lines;
            }

            string? text = AtomicFile.TryReadAllText(FilePath);

            // A file there that could not be read is not an empty one: kept as read, it would look empty from then on.
            if (text is null && stamp.Length >= 0)
            {
                _lines = null;

                return [];
            }

            IReadOnlyList<string> lines = string.IsNullOrWhiteSpace(text)
                ? []
                : [.. LinesOf(text)];
            _lines = (stamp, lines);

            return lines;
        }
    }

    private bool AppendLines<TLine>(IReadOnlyList<TLine> records)
    {
        if (records.Count == 0)
        {
            return true;
        }

        WaitingLines lines = new(string.Concat(records.Select(record => JsonSerializer.Serialize(record, TheseusJson.Compact) + "\n")), records.Count);

        Saves.Save(() => Queue(lines));

        return !lines.IsLost;
    }

    private bool Queue(WaitingLines lines)
    {
        lock (_queueing)
        {
            _waiting.Enqueue(lines);
        }

        return true;
    }

    /// <inheritdoc />
    public bool Flush()
    {
        lock (_appending)
        {
            return WriteWaiting();
        }
    }

    private bool WriteWaiting()
    {
        bool isWritten = true;

        while (NextWaiting() is { } lines)
        {
            AppendText(lines);
            isWritten &= !lines.IsLost;
        }

        return isWritten;
    }

    private WaitingLines? NextWaiting()
    {
        lock (_queueing)
        {
            return _waiting.TryPeek(out WaitingLines? lines) ? lines : null;
        }
    }

    // No lock is held between attempts, so neither a read nor another append waits for whoever holds the file.
    private void AppendText(WaitingLines lines)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                lock (_gate)
                {
                    Write(lines.Text);
                    Landed();
                }

                return;
            }
            catch (IOException) when (attempt < Attempts - 1)
            {
                Thread.Sleep(RetryDelay);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                TheseusLog.Warning(exception, "Could not write {Count} record(s) to {Path}", lines.Count, FilePath);
                lines.IsLost = true;

                lock (_gate)
                {
                    _lines = null;
                    _records = null;
                    Landed();
                }

                return;
            }
        }
    }

    private void Landed()
    {
        lock (_queueing)
        {
            _waiting.Dequeue();
            _appended++;
        }
    }

    private void Write(string text)
    {
        SaveMoves.Shared.Adding(FilePath);

        if (Path.GetDirectoryName(FilePath) is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
        }

        using FileStream file = new(FilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);

        if (EndsMidLine(file))
        {
            text = "\n" + text;
        }

        file.Seek(0, SeekOrigin.End);
        file.Write(Encoding.GetBytes(text));
        Keep(text);
    }

    private void Keep(string text)
    {
        if (!_onlyWriter)
        {
            return;
        }

        List<string> added = [.. LinesOf(text)];

        if (_lines is { } lines)
        {
            _lines = (lines.Stamp, [.. lines.Lines, .. added]);
        }

        if (_records is { } records)
        {
            _records = (records.Stamp, [.. records.Records, .. Parse(added)]);
        }
    }

    private static bool EndsMidLine(FileStream file)
    {
        if (file.Length == 0)
        {
            return false;
        }

        file.Seek(-1, SeekOrigin.End);

        return file.ReadByte() != '\n';
    }
}
