using System.IO;
using Theseus.App.Services;
using Theseus.Model.Diagnostics;
using Theseus.Model.Terminal;
using Theseus.Model.Stopping;

namespace Theseus.App.ViewModels;

/// <summary>
/// Carries out one press of Stop: looks at what each session was asked before, writes its request, and wakes, interrupts
/// or brings forward the ones that need it. All of it reads files or waits on a terminal, so none of it runs on the
/// window's thread.
/// </summary>
/// <param name="stores">The requests, and the terminals to type into.</param>
/// <param name="asking">Writes a request.</param>
/// <param name="exits">The stops already finished with.</param>
/// <param name="hookSettings">Reads the settings the stop hook is installed in.</param>
/// <param name="wake">Types into an idle session's console.</param>
/// <param name="askHeadless">Asks a card's headless run to stop; whether its turn was still going.</param>
/// <param name="now">The time now.</param>
/// <param name="log">Where each stop is logged.</param>
public sealed class StopPress(ShellStores stores, StopAsking asking, ExitsTyped exits, Func<string?> hookSettings,
    Func<StopStep, string, ConsoleTypingOutcome> wake, Func<string, bool> askHeadless, Func<DateTimeOffset> now, BackgroundLog log)
{
    /// <summary>Asks each session in turn. One that cannot be asked does not hold up the rest.</summary>
    /// <param name="sessions">The sessions.</param>
    /// <param name="cutShortWaits">Whether a session waiting on its user is cut short rather than left for the user to answer.</param>
    public IReadOnlyList<StoppedSession> Carry(IReadOnlyList<SessionToStop> sessions, bool cutShortWaits)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        bool installed = HookInstallation.IsInstalled(hookSettings());

        return [.. sessions.Select(session => Stopped(session, installed, cutShortWaits))];
    }

    /// <summary>
    /// Asks one session to stop for another: it never cuts a turn short and never hands the owner text to paste, so without the
    /// stop hook it says the user must stop it.
    /// </summary>
    public StopAskedBySession AskForSession(SessionToStop session)
    {
        ArgumentNullException.ThrowIfNull(session);
        StopStep step = session.Step;

        if (!HookInstallation.IsInstalled(hookSettings()))
        {
            return new StopAskedBySession([], $"Theseus's stop hook is not installed, so {step.Title} cannot be asked to stop from here; the user must stop it.");
        }

        try
        {
            if (StillHandingOver(session) is not null)
            {
                return new StopAskedBySession([], null);
            }

            return asking.AskAndWake(step, session.StartedUtc) is { } asked
                ? new StopAskedBySession(asked, null)
                : new StopAskedBySession([], $"{step.Title} was not asked to stop: {StopAsking.NotWritten}");
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            log.Error(failure, "Could not ask {Workstream} to stop", [step.WorkstreamKey]);

            return new StopAskedBySession([], $"{step.Title} was not asked to stop: {failure.Message}");
        }
    }

    private StoppedSession Stopped(SessionToStop session, bool installed, bool cutShortWaits)
    {
        try
        {
            return session.IsHeadless ? StoppedHeadless(session.Step) : StoppedInItsTab(session, installed, cutShortWaits);
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            log.Error(failure, "Could not ask {Workstream} to stop", [session.Step.WorkstreamKey]);

            return new StoppedSession(session.Step, StopResult.Failed) { Failure = failure.Message };
        }
    }

    // A headless run has no console to type into: its stop is written into the run itself.
    private StoppedSession StoppedHeadless(StopStep step)
    {
        log.Information("Asked the headless run of {Workstream} to hand over and stop", [step.WorkstreamKey]);

        return new StoppedSession(step, askHeadless(step.WorkstreamKey) ? StopResult.Asked : StopResult.Ending);
    }

    private StoppedSession StoppedInItsTab(SessionToStop session, bool installed, bool cutShortWaits)
    {
        StopStep step = session.Step;
        PendingStopRequest? unread = stores.StopRequests.Waiting(step.SessionId);
        PendingStopRequest? delivered = StillHandingOver(session);

        switch (StopRouting.For(step.Lifecycle, installed, unread is not null, delivered is not null, cutShortWaits))
        {
            case StopRoute.AlreadyDelivered:
                log.Information("Did not ask {Workstream} again: it has already been handed its stop", [step.WorkstreamKey]);

                return new StoppedSession(step, StopResult.AlreadyHanded)
                {
                    Unread = unread, Delivered = delivered, HandoffWritten = StopTiming.HandoffWrittenUtc(delivered!.HandoffPath),
                };

            case StopRoute.WaitForTurnEnd:
                return Requested(session, StopResult.Asked);

            case StopRoute.Interrupt:
                return Reached(Requested(session, StopResult.Asked), requested => Typed(requested, step, isCutIn: true));

            case StopRoute.Nudge:
                return Reached(Requested(session, StopResult.Asked), requested => Typed(requested, step, isCutIn: false));

            case StopRoute.AnswerItFirst:
                return Reached(Requested(session, StopResult.WaitsOnTheUser), waiting =>
                {
                    stores.Focus(step.Pid, step.SessionName);

                    return waiting;
                });

            case StopRoute.PasteYourself:
                return new StoppedSession(step, StopResult.ToPaste);

            default:
                return new StoppedSession(step, StopResult.Nothing);
        }
    }

    private StoppedSession Requested(SessionToStop session, StopResult result)
    {
        if (!asking.Write(session.Step, session.StartedUtc))
        {
            throw new IOException(StopAsking.NotWritten);
        }

        return new StoppedSession(session.Step, result) { IsRequested = true };
    }

    // Its request stands whatever the terminal does, so a terminal that fails leaves the session asked, not the stop failed.
    private StoppedSession Reached(StoppedSession requested, Func<StoppedSession, StoppedSession> reach)
    {
        try
        {
            return reach(requested);
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            log.Error(failure, "{Workstream} was asked to stop, but its terminal could not be reached", [requested.Step.WorkstreamKey]);

            return requested with { Result = StopResult.NotReached };
        }
    }

    // An idle session is woken through its console first, which takes no focus; typing into its tab is kept for when that
    // cannot join the console, and for cutting a turn short.
    private StoppedSession Typed(StoppedSession requested, StopStep step, bool isCutIn)
    {
        ConsoleTypingOutcome woken = isCutIn ? ConsoleTypingOutcome.NotAttached : wake(step, StopRouting.NudgeMarker);
        NudgeOutcome nudge = woken switch
        {
            ConsoleTypingOutcome.Sent => NudgeOutcome.Sent,
            ConsoleTypingOutcome.NotAttached or ConsoleTypingOutcome.NoInput =>
                stores.TypeInTab(step.Pid, step.SessionName, StopRouting.NudgeMarker, isCutIn),
            _ => NudgeOutcome.Refused,
        };

        log.Information(isCutIn
                ? "Interrupted {Workstream}, which was still working after being asked, or waiting on its user when its project stopped: {Outcome}"
                : "Nudged {Workstream}, which was idle and would otherwise never take another turn: {Outcome}",
            [step.WorkstreamKey, nudge]);

        return requested with
        {
            Result = nudge switch
            {
                NudgeOutcome.Sent => isCutIn ? StopResult.Interrupted : StopResult.Asked,
                NudgeOutcome.BlockedByElevation => StopResult.BlockedByElevation,
                _ => StopResult.NotReached,
            },
        };
    }

    /// <summary>The request a session was handed and is still answering, or null.</summary>
    public PendingStopRequest? StillHandingOver(SessionToStop session)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (stores.StopRequests.Delivered(session.Step.SessionId) is not { } handed
            || session.StartedUtc is not { } started
            || SessionClosing.HandedBefore(handed, started))
        {
            return null;
        }

        if (!SessionClosing.IsSpent(handed, session.Status, now()))
        {
            return handed;
        }

        // Answered long ago and still open: left in place, it would turn away every later stop until it expired.
        if (stores.StopRequests.Retire(session.Step.SessionId) && !exits.IsFinished(handed))
        {
            StopTiming.ReportUnfinished(handed, delivered: true, StopRemoval.AskedAgain, now());
        }

        return null;
    }
}
