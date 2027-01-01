using System.Text.Json;

namespace Theseus.Model.Persistence;

/// <summary>
/// The one store for a JSON document Theseus owns: one read, write and failure policy for every such file. It reads its
/// file once and keeps the text, so memory is authoritative for a file only Theseus writes; every load parses that text
/// afresh, so no caller can change what another is given. A file that is there but cannot be read is handled by its
/// <see cref="GuardedFile"/>.
/// </summary>
/// <typeparam name="T">The document.</typeparam>
public sealed class JsonDocumentStore<T> : IDeferredWrite
    where T : class
{
    private static readonly TimeSpan Coalescing = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(2);

    private readonly Func<string, T?> _parse;
    private readonly Func<T, string> _write;
    private readonly Lock _gate = new();
    private readonly Lock _writing = new();
    private string? _text;
    private bool _read;
    private string? _pending;
    private Timer? _timer;

    /// <summary>Creates a store over a file.</summary>
    /// <param name="path">The file.</param>
    /// <param name="what">What it holds, as a sentence names it after "could not read": "the links".</param>
    /// <param name="mode">How it opens when the file cannot be read.</param>
    /// <param name="health">Where problems are shown to the owner; the log alone when null.</param>
    /// <param name="options">The serialiser settings; <see cref="TheseusJson.Readable"/> when null.</param>
    /// <param name="parse">How the text is read, when a file needs more than deserialising, such as an older shape.</param>
    /// <param name="durability">When a change reaches the file.</param>
    public JsonDocumentStore(string path, string what, StoreFailureMode mode, StoreHealth? health = null,
        JsonSerializerOptions? options = null, Func<string, T?>? parse = null, Durability durability = Durability.Durable)
    {
        JsonSerializerOptions settings = options ?? TheseusJson.Readable;

        File = new GuardedFile(path, what, mode, health);
        Durability = durability;
        _parse = parse ?? (text => JsonSerializer.Deserialize<T>(text, settings));
        _write = document => JsonSerializer.Serialize(document, settings);
    }

    /// <summary>The guarded file under it, which knows whether it could be read.</summary>
    public GuardedFile File { get; }

    /// <summary>Where it is kept.</summary>
    public string FilePath => File.Path;

    /// <summary>When a change reaches the file.</summary>
    public Durability Durability { get; }

    /// <summary>Whether the file was there but could not be read.</summary>
    public bool IsUnreadable => File.IsUnreadable;

    /// <summary>
    /// The document, or null when there is no file yet or it could not be read. The file is read the first time only.
    /// </summary>
    public T? Load()
    {
        string? text;

        lock (_gate)
        {
            if (!_read)
            {
                // The first read's parse is the one the guard makes to tell a good file from a bad one; it is not repeated.
                T? parsed = null;
                _text = File.Open(read => (parsed = _parse(read)) is null ? null : read);
                _read = true;

                if (_pending is null)
                {
                    return parsed;
                }
            }

            text = _pending ?? _text;
        }

        return text is null ? null : _parse(text);
    }

    /// <summary>
    /// Saves the document whole; whether it was saved. A deferred store says yes once the change is queued, and reports a
    /// failed write on the board when it happens.
    /// </summary>
    public bool Save(T document)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (Durability == Durability.Deferred)
        {
            return Queue(document);
        }

        string text = _write(document);

        lock (_writing)
        {
            return Write(text);
        }
    }

    /// <summary>
    /// Queues the document for its file, as every save of a deferred store is, for a caller that flushes it itself or leaves
    /// it to the store; false when the file refuses every save. Touches no disk.
    /// </summary>
    public bool Queue(T document)
    {
        ArgumentNullException.ThrowIfNull(document);

        string text = _write(document);

        if (File.RefusesWrites)
        {
            return File.Write(text);
        }

        lock (_gate)
        {
            // Only the first change starts the wait: restarting it would let a stream of changes put the write off.
            if (_pending is null)
            {
                FlushAfter(Coalescing);
            }

            _pending = text;

            return true;
        }
    }

    /// <inheritdoc />
    public bool Flush()
    {
        lock (_writing)
        {
            string? text;

            lock (_gate)
            {
                text = _pending;
            }

            if (text is null)
            {
                return true;
            }

            bool written = File.Write(text, isTriedAgain: true);

            lock (_gate)
            {
                if (written)
                {
                    _text = text;
                    _read = true;
                }

                if (written && ReferenceEquals(_pending, text))
                {
                    _pending = null;
                }
                else if (!File.RefusesWrites)
                {
                    FlushAfter(written ? Coalescing : RetryAfter);
                }
            }

            return written;
        }
    }

    private void FlushAfter(TimeSpan wait)
    {
        _timer ??= new Timer(_ => Flush(), null, Timeout.Infinite, Timeout.Infinite);
        _timer.Change(wait, Timeout.InfiniteTimeSpan);
    }

    // The disk write runs outside _gate, so a load never waits for the disk; it is given the last document written.
    private bool Write(string text)
    {
        if (!File.Write(text))
        {
            return false;
        }

        lock (_gate)
        {
            _text = text;
            _read = true;
        }

        return true;
    }
}
