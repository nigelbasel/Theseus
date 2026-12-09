namespace Theseus.Model.Stopping;

/// <summary>
/// Text left in the tells folder for a session's next turn, which the stop hook hands it, joined to anything still
/// waiting for it so nothing told earlier is lost.
/// </summary>
public sealed class NextTurnTells
{
    private readonly StopRequestStore _waiting;

    public NextTurnTells(StopRequestStore waiting) => _waiting = waiting;

    /// <summary>Leaves it for the session until <paramref name="expires"/>; whether it was left.</summary>
    public bool Queue(string cardKey, string cardTitle, string? sessionId, string text, DateTimeOffset now, DateTimeOffset expires)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cardKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        if (string.IsNullOrWhiteSpace(sessionId) || StopRequestPath.For(_waiting.Root, sessionId) is null)
        {
            return false;
        }

        string? before = _waiting.Waiting(sessionId)?.Text;
        _waiting.Write(new PendingStopRequest(sessionId, cardKey, cardTitle,
            before is null ? text : $"{before}{Environment.NewLine}{Environment.NewLine}{text}", now, expires));

        return _waiting.Waiting(sessionId) is not null;
    }
}
