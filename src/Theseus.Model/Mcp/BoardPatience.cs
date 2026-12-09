namespace Theseus.Model.Mcp;

/// <summary>
/// How long a tool waits for work it queued on the board's thread. Past that the tool answers at once and the work
/// finishes when the board is free, so a busy window never holds a session's call past its client's timeout.
/// </summary>
public sealed class BoardPatience
{
    /// <summary>The wait that keeps a tool call inside its two-second budget.</summary>
    public static readonly TimeSpan Default = TimeSpan.FromMilliseconds(1500);

    /// <summary>Creates a patience of <paramref name="wait"/>.</summary>
    public BoardPatience(TimeSpan wait)
    {
        Wait = wait;
    }

    /// <summary>How long a tool waits.</summary>
    public TimeSpan Wait { get; }

    /// <summary>Whether <paramref name="work"/> ended within the wait, done or failed.</summary>
    public bool Ended(Task work)
    {
        ArgumentNullException.ThrowIfNull(work);

        try
        {
            return work.Wait(Wait);
        }
        catch (AggregateException)
        {
            return true;
        }
    }
}
