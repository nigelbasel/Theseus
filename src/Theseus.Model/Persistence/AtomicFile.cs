using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using Theseus.Model.Diagnostics;

namespace Theseus.Model.Persistence;

/// <summary>
/// Writes a file in one step from a reader's point of view. Four sessions can write plans inside
/// the same minute, and a half-flushed file that another process reads is otherwise guaranteed.
/// </summary>
public static class AtomicFile
{
    private const int SharingViolation = 32;
    private const int LockViolation = 33;
    private const int AccessDenied = 5;
    private const int FileExists = 80;
    private const int AlreadyExists = 183;

    private static readonly UTF8Encoding Encoding = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly ConcurrentDictionary<string, Lock> Writing = new(StringComparer.OrdinalIgnoreCase);
    private static readonly TimeSpan DefaultRetryLimit = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan LongWait = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Writes <paramref name="contents"/> to <paramref name="path"/>, replacing it wholesale, and keeps the version it
    /// replaced as <c>&lt;name&gt;.bak</c>. The text is flushed to disk before it takes the file's place, so a crash leaves
    /// either the old version or the new one. Throws when it could not be written: a caller is always told.
    /// </summary>
    /// <param name="keepsReplaced">False to leave the backup as it is, when the version replaced is not a good one.</param>
    /// <param name="givesUpAfter">
    /// How long another process's hold on the file is waited out before the save fails; two seconds when not given.
    /// </param>
    public static void WriteAllText(string path, string contents, bool keepsReplaced = true, TimeSpan? givesUpAfter = null)
    {
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string temporary = Path.Combine(directory ?? string.Empty, $"{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        string backup = path + ".bak";

        // Two Replace calls on one file would each back up what the other is replacing.
        lock (Writing.GetOrAdd(Path.GetFullPath(path), _ => new Lock()))
        {
            Replace(path, contents, temporary, backup, keepsReplaced, givesUpAfter ?? DefaultRetryLimit);
        }
    }

    private static void Replace(string path, string contents, string temporary, string backup, bool keepsReplaced, TimeSpan givesUpAfter)
    {
        string keeping = temporary + ".bak.tmp";

        try
        {
            using (FileStream stream = new(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(Encoding.GetBytes(contents));
                stream.Flush(flushToDisk: true);
            }

            FileStamp? kept = null;

            // Not File.Replace: it moves the old version away before it moves the new one in, and leaves no file between.
            RetrySharing(path, givesUpAfter, waited =>
            {
                bool replaces = File.Exists(path);
                FileStamp replaced = Stamp(path);

                if (replaces && keepsReplaced && replaced != kept)
                {
                    File.Copy(path, keeping, overwrite: true);

                    using (FileStream copied = new(keeping, FileMode.Open, FileAccess.Write, FileShare.None))
                    {
                        copied.Flush(flushToDisk: true);
                    }

                    SaveMoves.Shared.Move(backup, () => File.Move(keeping, backup, overwrite: true), waited);
                    kept = replaced;
                }

                // A file made since it was looked for is contention, so that it too is kept before it is replaced.
                SaveMoves.Shared.Move(path, () => File.Move(temporary, path, overwrite: replaces), waited);
            });
        }
        catch
        {
            TryDelete(temporary);
            TryDelete(keeping);

            throw;
        }
    }

    /// <summary>The length and last write time of the file at <paramref name="path"/> now.</summary>
    public static FileStamp Stamp(string path)
    {
        FileInfo file = new(path);

        return file.Exists ? new FileStamp(file.Length, file.LastWriteTimeUtc) : new FileStamp(-1, DateTime.MinValue);
    }

    /// <summary>
    /// Reads a file without blocking a concurrent writer, returning null if it is missing or locked. For logs and files
    /// other processes own; a store reads through <see cref="GuardedFile"/>, which tells the two apart.
    /// </summary>
    public static string? TryReadAllText(string path)
    {
        try
        {
            return ReadShared(path);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
        catch (IOException exception)
        {
            TheseusLog.Warning(exception, "Could not read {Path}, most likely because it is being written", path);

            return null;
        }
        catch (UnauthorizedAccessException exception)
        {
            TheseusLog.Warning(exception, "Not allowed to read {Path}", path);

            return null;
        }
    }

    private static string ReadShared(string path) => SaveMoves.Shared.Read(path, () =>
    {
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using StreamReader reader = new(stream, Encoding, detectEncodingFromByteOrderMarks: true);

        return reader.ReadToEnd();
    });

    // A wait for a read in this process to finish is not counted against the retries another process's hold is given.
    private static void RetrySharing(string path, TimeSpan givesUpAfter, Action<Action<TimeSpan>> write)
    {
        Stopwatch elapsed = Stopwatch.StartNew();
        TimeSpan turns = TimeSpan.Zero;
        int retries = 0;

        try
        {
            while (true)
            {
                try
                {
                    write(waited => turns += waited);

                    return;
                }
                catch (Exception exception) when (IsContention(exception) && elapsed.Elapsed - turns < givesUpAfter)
                {
                    retries++;
                    Thread.Sleep(5);
                }
            }
        }
        finally
        {
            if ((retries > 0 && elapsed.Elapsed > LongWait) || turns > LongWait)
            {
                TheseusLog.Warning("Saving {Path} waited {Milliseconds} ms because it was open elsewhere, {Thread}", path,
                    elapsed.ElapsedMilliseconds, SynchronizationContext.Current is null ? "in the background" : "on the window's thread");
            }
        }
    }

    private static bool IsContention(Exception exception) =>
        exception is UnauthorizedAccessException
        || (exception is IOException and not FileNotFoundException and not DirectoryNotFoundException
            && (exception.HResult & 0xFFFF) is SharingViolation or LockViolation or AccessDenied or FileExists or AlreadyExists);

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            TheseusLog.Warning(exception, "Could not remove the temporary file {Path}", path);
        }
    }
}
