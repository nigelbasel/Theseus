namespace Theseus.App.ViewModels;

/// <summary>
/// The presses of Stop still being carried out in the background. A session whose stop is under way is not asked a second
/// time by another press.
/// </summary>
public sealed class StopsUnderWay(Func<string, Func<Action>, Task> offThread)
{
    private readonly HashSet<string> _sessions = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether a press covering this session has yet to come back.</summary>
    public bool Covers(string? session) => session is not null && _sessions.Contains(session);

    /// <summary>Carries out a press for those of <paramref name="asked"/> no earlier press still covers.</summary>
    /// <param name="asked">The sessions the press covers.</param>
    /// <param name="carry">Asks them, off the window's thread.</param>
    /// <param name="begun">Told of the sessions being asked, before it begins.</param>
    /// <param name="done">Takes what came of it, on the window's thread.</param>
    public async void Begin(IReadOnlyList<SessionToStop> asked, Func<IReadOnlyList<SessionToStop>, IReadOnlyList<StoppedSession>> carry,
        Action<IReadOnlyList<SessionToStop>> begun, Action<IReadOnlyList<StoppedSession>> done)
    {
        List<SessionToStop> sessions = [.. asked.Where(session => _sessions.Add(session.Step.SessionId))];

        if (sessions.Count == 0)
        {
            return;
        }

        begun(sessions);

        try
        {
            await offThread(sessions.Count == 1 ? $"Asking {sessions[0].Step.Title} to stop…" : $"Asking {sessions.Count} sessions to stop…", () =>
            {
                IReadOnlyList<StoppedSession> stopped = carry(sessions);

                return () =>
                {
                    // Before the board is read again, which would otherwise still show them as being asked.
                    Forget(sessions);
                    done(stopped);
                };
            });
        }
        finally
        {
            Forget(sessions);
        }
    }

    private void Forget(IReadOnlyList<SessionToStop> sessions) => _sessions.ExceptWith(sessions.Select(session => session.Step.SessionId));
}
