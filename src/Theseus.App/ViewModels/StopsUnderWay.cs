namespace Theseus.App.ViewModels;

/// <summary>
/// The presses of Stop still being carried out in the background. A session whose stop is under way is not asked a second
/// time by another press, but what that press marked is taken back too when the session cannot be asked.
/// </summary>
public sealed class StopsUnderWay(Func<string, Func<Action>, Task> offThread)
{
    private readonly Dictionary<string, List<Action<string>>> _takenBack = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether a press covering this session has yet to come back.</summary>
    public bool Covers(string? session) => session is not null && _takenBack.ContainsKey(session);

    /// <summary>Carries out a press for those of <paramref name="asked"/> no earlier press still covers.</summary>
    /// <param name="asked">The sessions the press covers.</param>
    /// <param name="carry">Asks them, off the window's thread.</param>
    /// <param name="begun">Told of the sessions being asked, before it begins.</param>
    /// <param name="notAsked">Given the card of each session that could not be asked, to take back what the press marked on it; null when it marked nothing.</param>
    /// <param name="done">Takes what came of it, on the window's thread.</param>
    public async void Begin(IReadOnlyList<SessionToStop> asked, Func<IReadOnlyList<SessionToStop>, IReadOnlyList<StoppedSession>> carry,
        Action<IReadOnlyList<SessionToStop>> begun, Action<string>? notAsked, Action<IReadOnlyList<StoppedSession>> done)
    {
        List<SessionToStop> sessions = [.. asked.Where(session => _takenBack.TryAdd(session.Step.SessionId, []))];

        if (notAsked is not null)
        {
            foreach (SessionToStop session in asked)
            {
                _takenBack[session.Step.SessionId].Add(notAsked);
            }
        }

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
                    TakeBack(stopped);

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

    // The latest press first, so each finds its card as that press left it.
    private void TakeBack(IReadOnlyList<StoppedSession> stopped)
    {
        foreach (StoppedSession session in stopped.Where(session => session.Result == StopResult.Failed))
        {
            foreach (Action<string> notAsked in Enumerable.Reverse(_takenBack[session.Step.SessionId]))
            {
                notAsked(session.Step.WorkstreamKey);
            }
        }
    }

    private void Forget(IReadOnlyList<SessionToStop> sessions)
    {
        foreach (SessionToStop session in sessions)
        {
            _takenBack.Remove(session.Step.SessionId);
        }
    }
}
