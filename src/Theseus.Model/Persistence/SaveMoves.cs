using System.Collections.Concurrent;
using System.Diagnostics;

namespace Theseus.Model.Persistence;

/// <summary>
/// Lets a save in this process move a new version over a file only while no read made through <see cref="Read{T}"/> has
/// it open. Windows refuses that move while the file is open, even to a reader that shares it for deletion, so a reader in
/// this process of a file <see cref="AtomicFile"/> saves reads through here to be sure of never holding a save up that way.
/// </summary>
public sealed class SaveMoves
{
    private readonly ConcurrentDictionary<string, Lock> _files = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The one that <see cref="AtomicFile"/>'s saves take their turn through.</summary>
    public static SaveMoves Shared { get; } = new();

    /// <summary>Told of each file about to be saved or added to, on the thread that does it.</summary>
    public event Action<string>? Saving;

    /// <summary>Reads <paramref name="path"/> through <paramref name="read"/>, when no save is moving a version over it.</summary>
    public T Read<T>(string path, Func<T> read)
    {
        ArgumentNullException.ThrowIfNull(read);

        lock (For(path))
        {
            return read();
        }
    }

    /// <summary>
    /// Moves a version over <paramref name="path"/> through <paramref name="move"/>, when no read made here has it open, and
    /// tells <paramref name="waited"/> how long it waited for its turn.
    /// </summary>
    public void Move(string path, Action move, Action<TimeSpan> waited)
    {
        ArgumentNullException.ThrowIfNull(move);
        ArgumentNullException.ThrowIfNull(waited);
        Saving?.Invoke(path);
        long asked = Stopwatch.GetTimestamp();

        lock (For(path))
        {
            waited(Stopwatch.GetElapsedTime(asked));
            move();
        }
    }

    internal void Adding(string path) => Saving?.Invoke(path);

    private Lock For(string path) => _files.GetOrAdd(Path.GetFullPath(path), _ => new Lock());
}
