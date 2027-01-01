using Theseus.Model.Domain;
using Theseus.Model.Stopping;

namespace Theseus.App.ViewModels;

/// <summary>
/// Writes the requests that ask sessions to stop. A stopped project's sessions that registered since are asked off the
/// window's thread, since reading and writing requests and typing into a console have no bound.
/// </summary>
/// <param name="life">How long a request stands before it lapses.</param>
/// <param name="offThread">Runs a read off the window's thread, saying what it does, and applies what it returns on it.</param>
/// <param name="wake">Types a harmless word into an idle session's console, so it takes a turn and finds its request.</param>
/// <param name="asked">On the window's thread, with the sessions just asked.</param>
public sealed class StopAsking(IStopRequestStore requests, Func<DateTimeOffset> now, TimeSpan life,
    Func<string, Func<Action>, Task> offThread, Action<StopStep> wake, Action<IReadOnlyList<StopStep>> asked)
{
    /// <summary>Said of a session whose request could not be written.</summary>
    public const string NotWritten = "its request could not be saved. Theseus's log says why.";

    /// <summary>Asks one session to stop; false when its request could not be written.</summary>
    public bool Write(StopStep step, DateTimeOffset? startedUtc)
    {
        ArgumentNullException.ThrowIfNull(step);

        return requests.Write(new PendingStopRequest(step.SessionId, step.WorkstreamKey, step.Title, step.Text, now(), now().Add(life))
        {
            HandoffPath = step.HandoffPath,
        }, startedUtc);
    }

    /// <summary>Asks one session to stop and says it was asked; false when its request could not be written.</summary>
    public bool Ask(StopStep step, DateTimeOffset? startedUtc)
    {
        bool isWritten = Write(step, startedUtc);
        asked(isWritten ? [step] : []);

        return isWritten;
    }

    /// <summary>
    /// Asks one session to stop unless a request waits for it, and wakes it when idle: the session when it is newly asked, none
    /// when a request waited, and null when its request could not be written. Not for the window's thread.
    /// </summary>
    public IReadOnlyList<StopStep>? AskAndWake(StopStep step, DateTimeOffset? startedUtc)
    {
        ArgumentNullException.ThrowIfNull(step);

        bool isWaiting = requests.Waiting(step.SessionId) is not null;

        if (!isWaiting && !Write(step, startedUtc))
        {
            return null;
        }

        if (step.Lifecycle == SessionLifecycle.Idle)
        {
            wake(step);
        }

        return isWaiting ? [] : [step];
    }

    /// <summary>In the background, asks each session that has no request waiting or handed to the run it is in, and wakes an idle one.</summary>
    public async Task InBackground(IReadOnlyList<(StopStep Step, DateTimeOffset? StartedUtc)> asking,
        string what = "Asking a stopped project's sessions to stop…")
    {
        ArgumentNullException.ThrowIfNull(asking);

        if (asking.Count == 0)
        {
            return;
        }

        await offThread(what, () =>
        {
            List<StopStep> sent = [];

            foreach ((StopStep step, DateTimeOffset? started) in asking.Where(each => requests.Waiting(each.Step.SessionId) is null
                         && !IsHandedToThisRun(each.Step.SessionId, each.StartedUtc)))
            {
                if (!Write(step, started))
                {
                    continue;
                }

                sent.Add(step);

                if (step.Lifecycle == SessionLifecycle.Idle)
                {
                    wake(step);
                }
            }

            return () => asked(sent);
        }).ConfigureAwait(true);
    }

    private bool IsHandedToThisRun(string sessionId, DateTimeOffset? startedUtc) => requests.Delivered(sessionId) is { } handed
        && !(startedUtc is { } started && SessionClosing.HandedBefore(handed, started));
}
