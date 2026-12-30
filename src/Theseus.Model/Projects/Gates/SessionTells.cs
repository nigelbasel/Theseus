using Theseus.Model.Stopping;

namespace Theseus.Model.Projects;

/// <summary>
/// Telling a card's session what the owner did on the board (1.1e AC 27, 27a; review of PR 6, finding 1): every event is
/// logged for events(); a running session is told with its next turn, joined to anything still waiting for it, through
/// the tells folder the stop hook reads; a start takes what waits, so nothing is told twice or left behind.
/// </summary>
public sealed class SessionTells
{
    private readonly IStopRequestStore _waiting;
    private readonly OwnerEventLog _log;

    /// <summary>Creates the tells over the folder the hook reads and the owner event log.</summary>
    public SessionTells(IStopRequestStore waiting, OwnerEventLog log)
    {
        _waiting = waiting;
        _log = log;
    }

    /// <summary>The tells folder's store, swept beside the stop requests.</summary>
    public IStopRequestStore Waiting => _waiting;

    /// <summary>
    /// Logs it, and queues it for the session's next turn when the card is running with a session Theseus can address;
    /// whether it was queued. A card that is not running is never started from here.
    /// </summary>
    public bool Tell(string cardKey, string cardTitle, bool isRunning, string? sessionId, string text, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cardKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        _log.Add(new OwnerEvent(cardKey, text, now));

        return isRunning && Queue(cardKey, cardTitle, sessionId, text, now);
    }

    /// <summary>
    /// Queues it for the session's next turn, joined to anything still waiting, without logging it as the owner's: work a
    /// session hands to another card is that session's. Whether it was queued.
    /// </summary>
    public bool Queue(string cardKey, string cardTitle, string? sessionId, string text, DateTimeOffset now) =>
        new NextTurnTells(_waiting).Queue(cardKey, cardTitle, sessionId, text, now, now + AcceptedTell.Waits);

    /// <summary>Has what waits for a session wait for the one that took its place, for as long as it had left.</summary>
    public void Follow(string? from, string to, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(from) || string.Equals(from, to, StringComparison.OrdinalIgnoreCase) || _waiting.Waiting(from) is not { } waiting)
        {
            return;
        }

        if (waiting.ExpiresUtc <= now || new NextTurnTells(_waiting).Queue(waiting.WorkstreamKey, waiting.WorkstreamTitle, to, waiting.Text, now, waiting.ExpiresUtc))
        {
            TakeForStart(from, now);
        }
    }

    /// <summary>What waits for a session, taken for the start that resumes it, so its opening is told instead; null when none.</summary>
    public string? TakeForStart(string? sessionId, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || _waiting.Waiting(sessionId) is not { } waiting)
        {
            return null;
        }

        _waiting.Claim(sessionId, now);
        _waiting.Retire(sessionId);

        return waiting.ExpiresUtc > now ? waiting.Text : null;
    }
}
