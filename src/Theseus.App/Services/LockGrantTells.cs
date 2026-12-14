using Theseus.Model.Locks;
using Theseus.Model.Sessions;
using Theseus.Model.Stopping;
using Theseus.Model.Terminal;

namespace Theseus.App.Services;

/// <summary>
/// Tells the session that queued a request that it has been granted: the text waits for its next turn, and an idle
/// session is woken to take it, the way a duty's run is handed to one.
/// </summary>
/// <param name="hookInstalled">Whether Theseus's stop hook is registered, without which a session never takes what waits.</param>
/// <param name="wake">Types a line into a session's console, by its process id.</param>
public sealed class LockGrantTells(
    NextTurnTells tells,
    IClaudeSessionRegistry sessions,
    Func<string, string> titleOf,
    Func<bool> hookInstalled,
    Func<int, string, ConsoleTypingOutcome> wake)
{
    public LockGrantTold Tell(LockGrantNotice notice)
    {
        ArgumentNullException.ThrowIfNull(notice);

        if (!hookInstalled())
        {
            return new LockGrantTold(false, "Theseus's stop hook is not installed, so the session that queued it cannot be told.");
        }

        if (!tells.Queue(notice.Card, titleOf(notice.Card), notice.SessionId, notice.Text, notice.GrantedUtc, notice.ReservedUntilUtc))
        {
            return new LockGrantTold(false, "The notice could not be left for the session that queued it.");
        }

        if (sessions.Read().WithSessionId(notice.SessionId).FirstOrDefault() is not { } session
            || !string.Equals(session.Status, "idle", StringComparison.OrdinalIgnoreCase))
        {
            return new LockGrantTold(true, "Told with the session's next turn.");
        }

        ConsoleTypingOutcome outcome = wake(session.Pid, StopRouting.HandInMarker);

        return outcome == ConsoleTypingOutcome.Sent
            ? new LockGrantTold(true, "Told; the idle session was woken to take it.")
            : new LockGrantTold(true, $"Left for the session's next turn, but the idle session could not be woken ({outcome}): the user must press Enter in its tab.");
    }
}
