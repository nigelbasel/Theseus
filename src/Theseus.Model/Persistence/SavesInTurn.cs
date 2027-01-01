namespace Theseus.Model.Persistence;

/// <summary>
/// Saves a document that is kept in memory. Each save writes the document as it is when its turn comes, so an older one
/// never lands over a newer, and its owner holds no lock that a reader wants while the disk is waited for.
/// </summary>
/// <param name="write">Writes the document as it is now; whether it was written.</param>
public sealed class SavesInTurn(Func<bool> write) : IDeferredWrite
{
    private readonly Lock _writing = new();
    private int _asked;
    private int _written;

    /// <summary>
    /// Takes a save to be made off the window's thread, or returns false for one whose caller is to make it and wait, as a
    /// session's is, since the session is told its change was kept. Null makes every caller wait.
    /// </summary>
    public Func<Action, bool>? Later { get; set; }

    /// <summary>Saves a change just made in memory; whether it was saved. One taken to be made later counts as saved: a failure is shown when it happens.</summary>
    public bool Save()
    {
        Interlocked.Increment(ref _asked);

        return Later?.Invoke(Flush) == true || Write();
    }

    /// <inheritdoc />
    public void Flush() => Write();

    private bool Write()
    {
        lock (_writing)
        {
            int asked = Volatile.Read(ref _asked);

            if (asked != _written)
            {
                if (!write())
                {
                    return false;
                }

                _written = asked;
            }

            return true;
        }
    }
}
