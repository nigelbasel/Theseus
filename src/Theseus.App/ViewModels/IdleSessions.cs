using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Reporting;
using Theseus.Model.Stopping;
using Theseus.Model.Terminal;
using Theseus.Model.Worktrees;

namespace Theseus.App.ViewModels;

internal sealed class IdleSessions(IdleSessionsShell shell)
{
    private readonly HashSet<(string Session, DateTimeOffset IdleSince)> _checkedForMerge = [];
    private readonly HashSet<(string Session, DateTimeOffset IdleSince)> _couldNotWake = [];

    public void Look(IReadOnlyList<(WorkstreamCardViewModel Card, LiveSessionViewModel Session)> idle, List<DateTimeOffset> recheck)
    {
        DateTimeOffset now = shell.Now();

        foreach ((WorkstreamCardViewModel card, LiveSessionViewModel session) in idle)
        {
            if (session.StatusSinceUtc is not { } since || _couldNotWake.Contains((session.SessionId, since)))
            {
                continue;
            }

            if (now - since < MergedWork.Patience)
            {
                recheck.Add(since + MergedWork.Patience);

                continue;
            }

            if (now - since < IdleSpell.Patience)
            {
                recheck.Add(since + IdleSpell.Patience);
            }

            if (now - since < IdleSpell.Patience && _checkedForMerge.Contains((session.SessionId, since)))
            {
                continue;
            }

            if (shell.IsLeftAlone(card, session.SessionId))
            {
                continue;
            }

            DateTimeOffset? woken = LastUtc(card, CardEventKind.WokenIdle);

            switch (new IdleSpell(since, session.StartedUtc, woken).Next(now))
            {
                case IdleStep.Wake:
                    Tell(card, session.SessionId, since, IdleSpell.WakeText, CardEventKind.WokenIdle, "Woken after 30 minutes idle, to say what blocks it");
                    break;
                case IdleStep.AskToStop:
                    AskToStop(card);
                    break;
                default:
                    RemindIfMerged(card, session, since);
                    break;
            }
        }
    }

    public string WakeToRead(WorkstreamCardViewModel card)
    {
        if (card.Lifecycle == SessionLifecycle.Idle && shell.StepOf(card) is { } step)
        {
            if (shell.Wake(step, StopRouting.HandInMarker) != ConsoleTypingOutcome.Sent)
            {
                return $"{card.Title} could not be woken: press Enter in its tab and it is told.";
            }
        }

        return $"{card.Title} is told with its next turn.";
    }

    private void AskToStop(WorkstreamCardViewModel card)
    {
        if (shell.StepOf(card) is not { } step)
        {
            return;
        }

        shell.AskToStop(step);
        shell.Wake(step, StopRouting.NudgeMarker);
        Record(card, CardEventKind.AskedToEnd, "Asked to hand over and stop: idle since it was woken");
    }

    private void Tell(WorkstreamCardViewModel card, string sessionId, DateTimeOffset since, string text, CardEventKind kind, string said)
    {
        if (shell.StepOf(card) is not { } step || !shell.Tell(card, sessionId, text))
        {
            return;
        }

        if (shell.Wake(step, StopRouting.HandInMarker) != ConsoleTypingOutcome.Sent)
        {
            if (kind == CardEventKind.WokenIdle)
            {
                _couldNotWake.Add((sessionId, since));
            }

            return;
        }

        Record(card, kind, said);
    }

    private void RemindIfMerged(WorkstreamCardViewModel card, LiveSessionViewModel session, DateTimeOffset since)
    {
        List<Link> owed = [.. shell.Links().Where(link => link is { IsActive: true, Kind: LinkKind.ReportsBack }
            && string.Equals(link.From, card.Key, StringComparison.OrdinalIgnoreCase))];

        if (!_checkedForMerge.Add((session.SessionId, since)) || owed.Count == 0 || shell.WorkOf(card) is not { } work)
        {
            return;
        }

        _ = RemindIfMergedAsync(card, session, since, work, owed.Max(link => link.LatestReport?.AtUtc));
    }

    private async Task RemindIfMergedAsync(WorkstreamCardViewModel card, LiveSessionViewModel session, DateTimeOffset since,
        MergedWork work, DateTimeOffset? reported)
    {
        IGit git = shell.Git();
        Action remind = await shell.OffThread(() => work.LastCommitUtc(git) is { } commit && !(reported >= commit)
            ? () => Remind(card, session, since, commit)
            : () => { });
        remind();
    }

    private void Remind(WorkstreamCardViewModel card, LiveSessionViewModel session, DateTimeOffset since, DateTimeOffset commit)
    {
        if (card.Lifecycle != SessionLifecycle.Idle || session.StatusSinceUtc != since || shell.IsLeftAlone(card, session.SessionId)
            || LastUtc(card, CardEventKind.RemindedToReport) >= commit)
        {
            return;
        }

        Tell(card, session.SessionId, since, MergedWork.RemindText, CardEventKind.RemindedToReport, "Reminded to report: its work is merged and not reported");
    }

    private DateTimeOffset? LastUtc(WorkstreamCardViewModel card, CardEventKind kind) =>
        shell.Stores.CardEvents.For(card.Key).Where(each => each.Kind == kind).Select(each => (DateTimeOffset?)each.AtUtc).Max();

    private void Record(WorkstreamCardViewModel card, CardEventKind kind, string said) =>
        shell.Stores.CardEvents.Append(new CardEvent(shell.Now(), card.Key, said) { Kind = kind });
}
