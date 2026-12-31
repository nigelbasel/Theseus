using Theseus.App.Services;
using Theseus.Model.Abstractions;
using Theseus.Model.Diagnostics;
using Theseus.Model.Domain;
using Theseus.Model.Persistence;
using Theseus.Model.Stopping;
using Theseus.Model.Terminal;

namespace Theseus.App.ViewModels;

/// <summary>
/// Types /exit into a session that has handed over, and records that it closed. Typing waits on a terminal, so it runs off
/// the window's thread.
/// </summary>
/// <param name="stores">The requests, the cards' histories and the terminals to type into.</param>
/// <param name="runs">The runs its end is recorded in.</param>
/// <param name="now">The time now.</param>
/// <param name="log">Where each attempt is logged.</param>
public sealed class SessionExit(ShellStores stores, IRunLog runs, Func<DateTimeOffset> now, BackgroundLog log)
{
    /// <summary>Types it into the session's own console, which takes no focus, or into its tab when that console cannot be joined.</summary>
    /// <param name="workstream">The session's card.</param>
    /// <param name="session">The session.</param>
    /// <param name="delivered">The stop it was handed.</param>
    /// <param name="handoffWritten">When it wrote its handover.</param>
    public ExitAttempt Type(string workstream, LiveSessionViewModel session, PendingStopRequest delivered, DateTimeOffset? handoffWritten)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(delivered);
        NudgeOutcome outcome = Typed(session);

        log.Information("Closing {Workstream}, which was asked to stop and has handed over: {Outcome}", [workstream, outcome]);

        // A request whose keystrokes never landed is left, and Sweep expires it.
        if (outcome == NudgeOutcome.Sent)
        {
            Closed(workstream, delivered, handoffWritten);
        }

        return new ExitAttempt(ExitResults.From(outcome), now());
    }

    // A terminal that fails while it is typed into is one more /exit that did not land: said on the card, and tried again from there.
    private NudgeOutcome Typed(LiveSessionViewModel session)
    {
        try
        {
            return ConsoleTyping.TypeLine(session.Pid, SessionClosing.ExitCommand) switch
            {
                ConsoleTypingOutcome.Sent => NudgeOutcome.Sent,
                ConsoleTypingOutcome.NotAttached or ConsoleTypingOutcome.NoInput =>
                    stores.TypeInTab(session.Pid, session.Name, SessionClosing.ExitCommand, false),
                _ => NudgeOutcome.Refused,
            };
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            log.Error(failure, "Typing into the terminal of process {Pid} failed", [session.Pid]);

            return NudgeOutcome.Refused;
        }
    }

    private void Closed(string workstream, PendingStopRequest delivered, DateTimeOffset? handoffWritten)
    {
        // Taken off disk: the next Theseus, which does not know it was typed, would type /exit again.
        stores.StopRequests.Retire(delivered.SessionId);
        StopTiming.ReportFinished(delivered, handoffWritten, now());
        stores.CardEvents.Append(new CardEvent(now(), workstream, "Handed over, and /exit typed: its tab is closing") { Kind = CardEventKind.Stopped });

        // Recorded here, where it is certain: the reconcile files a session that vanishes as a crash.
        if (runs.Read()
                .Where(run => run.EndedUtc is null && string.Equals(run.ClaudeSessionId, delivered.SessionId, StringComparison.OrdinalIgnoreCase))
                .MaxBy(run => run.StartedUtc) is { } open)
        {
            runs.AppendEnd(new RunEnd(open.Id, now(), null, SessionExitReason.ClosedCleanly));
        }
    }
}
