using Theseus.Model.Locks;
using Theseus.Model.Sessions;
using Theseus.Model.Stopping;
using Theseus.Model.Terminal;

namespace Theseus.App.Services;

/// <summary>
/// Tells the session that queued a request that it has been granted: the text waits for its next turn, and an idle
/// session is woken to take it, the way a duty's run is handed to one.
/// </summary>
public sealed class LockGrantTells
{
    private readonly NextTurnTells _tells;
    private readonly IClaudeSessionRegistry _sessions;
    private readonly Func<string, string> _titleOf;

    public LockGrantTells(NextTurnTells tells, IClaudeSessionRegistry sessions, Func<string, string> titleOf)
    {
        _tells = tells;
        _sessions = sessions;
        _titleOf = titleOf;
    }

    /// <summary>Whether the notice was left for the session; an idle session is also woken to take it.</summary>
    public bool Tell(LockGrantNotice notice)
    {
        ArgumentNullException.ThrowIfNull(notice);

        if (!_tells.Queue(notice.Card, _titleOf(notice.Card), notice.SessionId, notice.Text, notice.GrantedUtc, notice.ReservedUntilUtc))
        {
            return false;
        }

        if (_sessions.Read().WithSessionId(notice.SessionId).FirstOrDefault() is { } session
            && string.Equals(session.Status, "idle", StringComparison.OrdinalIgnoreCase))
        {
            ConsoleTyping.TypeLine(session.Pid, StopRouting.HandInMarker);
        }

        return true;
    }

}
