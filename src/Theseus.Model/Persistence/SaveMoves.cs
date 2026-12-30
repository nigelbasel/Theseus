using System.Collections.Concurrent;

namespace Theseus.Model.Persistence;

/// <summary>
/// Keeps a save in this process from moving a new version over a file while this process is reading it. Windows refuses
/// that move while the file is open, even to a reader that shares it for deletion, so a save could run out of retries.
/// </summary>
public sealed class SaveMoves
{
    private readonly ConcurrentDictionary<string, Lock> _files = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The one every save and read in this process shares.</summary>
    public static SaveMoves InThisProcess { get; } = new();

    /// <summary>Reads <paramref name="path"/> through <paramref name="read"/>, when no save in this process is moving a version over it.</summary>
    public T Read<T>(string path, Func<T> read)
    {
        ArgumentNullException.ThrowIfNull(read);

        lock (For(path))
        {
            return read();
        }
    }

    /// <summary>Moves a version over <paramref name="path"/> through <paramref name="move"/>, when nothing in this process is reading it.</summary>
    public void Move(string path, Action move)
    {
        ArgumentNullException.ThrowIfNull(move);

        lock (For(path))
        {
            move();
        }
    }

    private Lock For(string path) => _files.GetOrAdd(Path.GetFullPath(path), _ => new Lock());
}
