namespace Theseus.Model.Stopping;

/// <summary>
/// Text left in the tells folder for a session's next turn, which the stop hook hands it, joined to anything still
/// waiting for it so nothing told earlier is lost. What is joined waits as long as the longest-lived text in it, so a text
/// that lapses sooner must say when.
/// </summary>
public sealed class NextTurnTells
{
    private readonly StopRequestStore _waiting;

    public NextTurnTells(StopRequestStore waiting) => _waiting = waiting;

    /// <summary>Leaves it for the session until <paramref name="expires"/> or later; whether it was left.</summary>
    public bool Queue(string cardKey, string cardTitle, string? sessionId, string text, DateTimeOffset now, DateTimeOffset expires)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cardKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        if (string.IsNullOrWhiteSpace(sessionId) || StopRequestPath.For(_waiting.Root, sessionId) is null)
        {
            return false;
        }

        PendingStopRequest? before = _waiting.Waiting(sessionId) is { } earlier && earlier.ExpiresUtc > now ? earlier : null;
        string joined = before is null ? text : $"{before.Text}{Environment.NewLine}{Environment.NewLine}{text}";
        DateTimeOffset until = before is not null && before.ExpiresUtc > expires ? before.ExpiresUtc : expires;

        _waiting.Write(new PendingStopRequest(sessionId, cardKey, cardTitle, joined, now, until));

        return _waiting.Waiting(sessionId)?.Text == joined;
    }
}
