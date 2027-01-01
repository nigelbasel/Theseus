namespace Theseus.Model.Persistence;

/// <summary>
/// Saves a document that is kept in memory, each change after the one before it. A caller waits for its own save, unless
/// <see cref="Later"/> takes it.
/// </summary>
/// <param name="queue">Queues the document as it is now for its file; false when the file refuses every save.</param>
/// <param name="file">Writes what is queued, and tries again by itself when that fails.</param>
public sealed class SavesInTurn(Func<bool> queue, IDeferredWrite file) : IDeferredWrite
{
    private readonly Lock _queueing = new();

    /// <summary>
    /// Takes a save to be made off the window's thread, or returns false for one whose caller is to wait, as a session
    /// does, since it is told its change was kept. Null makes every caller wait.
    /// </summary>
    public Func<Action, bool>? Later { get; set; }

    /// <summary>Saves a change just made in memory; whether it was saved. One taken to be made later counts as saved: a failure is shown when it happens.</summary>
    public bool Save()
    {
        // Read and queued as one, so an older document is never queued after a newer. No disk is touched here.
        lock (_queueing)
        {
            if (!queue())
            {
                return false;
            }
        }

        return Later?.Invoke(() => Flush()) == true || Flush();
    }

    /// <inheritdoc />
    public bool Flush() => file.Flush();
}
