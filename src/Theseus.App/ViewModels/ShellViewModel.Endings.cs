using Theseus.Model.Diagnostics;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Persistence;
using Theseus.Model.Projects;
using Theseus.Model.Reporting;
using Theseus.App.Services;
using Theseus.Model.Stopping;
using Theseus.Model.Terminal;

namespace Theseus.App.ViewModels;

/// <summary>
/// Sessions that end without the owner closing them: a stop or a hand-in reaches an idle session by typing a marker into
/// its own console, so the hook gives it what waits; and a card whose work is finished is asked to hand over and exit,
/// as <see cref="CardEnding"/> decides.
/// </summary>
public sealed partial class ShellViewModel
{
    /// <summary>What is typed into an idle session to start the turn that carries work handed to it.</summary>
    public const string HandInMarker = StopRouting.HandInMarker;

    // Each session is ended by itself once: a session resumed later under the same id is a new run, judged again.
    private readonly HashSet<(string Session, DateTimeOffset Started)> _endedByThemselves = [];
    private IdleSessions? _idle;

    // Each unattended session's tries after a transport error: the error last tried for, and how many tries in a row. Kept
    // for this run of Theseus only, so a restart begins counting again.
    private readonly Dictionary<string, (DateTimeOffset TriedForUtc, int Tries)> _transportTries = new(StringComparer.OrdinalIgnoreCase);

    private ConsoleTypingOutcome Wake(StopStep step, string marker)
    {
        ConsoleTypingOutcome outcome = ConsoleTyping.TypeLine(step.Pid, marker);

        TheseusLog.Information("Woke {Workstream} by typing {Marker} into its console: {Outcome}", step.WorkstreamKey, marker, outcome);

        return outcome;
    }

    private async Task<string?> HandInForSession(WorkstreamCardViewModel card, string instruction, string caller)
    {
        if (StepsFor([card]).FirstOrDefault() is not { } step)
        {
            return $"{card.Title} has no session to hand it to.";
        }

        string from = Board.Card(caller)?.Title ?? caller;
        SessionTells tells = Tells;
        string? refusal = null;

        await ReadShown($"Handing {card.Title} more work…", () =>
        {
            string? outcome = HandedIn(tells, step, $"{from} hands you more work: {instruction}");

            return () => refusal = outcome;
        });

        return refusal;
    }

    private string? HandedIn(SessionTells tells, StopStep step, string text)
    {
        if (!HookInstallation.IsInstalled(SettingsFile()))
        {
            return $"Theseus's stop hook is not installed, so {step.Title} cannot be handed work from here; the user must give it to it.";
        }

        if (!tells.Queue(step.WorkstreamKey, step.Title, step.SessionId, text, _clock.UtcNow))
        {
            return $"{step.Title}'s instruction could not be left for it; nothing was handed in.";
        }

        return Wake(step, HandInMarker) == ConsoleTypingOutcome.Sent ? null
            : $"{step.Title}'s instruction waits for its next turn, but its session could not be woken to take it: the user must press Enter in its tab.";
    }

    private void EndFinishedCards(DateTimeOffset now, List<DateTimeOffset> waiting,
        List<(WorkstreamCardViewModel Card, LiveSessionViewModel Session)> idle, SessionFiles files)
    {
        IReadOnlyList<Link> links = Chains?.AllLinks ?? [];
        IReadOnlySet<string> leads = ProjectLeadKeys();
        ILookup<string, DateTimeOffset?> handIns = _stores.CardEvents.All().Where(each => each.Instruction is not null)
            .ToLookup(each => each.CardKey, each => (DateTimeOffset?)each.AtUtc, StringComparer.OrdinalIgnoreCase);

        foreach ((WorkstreamCardViewModel card, LiveSessionViewModel session) in idle)
        {
            string sessionId = session.SessionId;

            if (_endedByThemselves.Contains((sessionId, session.StartedUtc)))
            {
                continue;
            }

            CardEndingFacts facts = new CardEndingFacts(card.Key, card.Workstream.Role, card.Lifecycle, session.StatusSinceUtc, session.StartedUtc, links)
            {
                LastHandInUtc = handIns[card.Key].Max(),
                IsLead = leads.Contains(card.Key),
                ScenariosWrittenUtc = files.ScenariosWrittenBy(card.Workstream),
            };

            if (CardEnding.Decide(facts, now) is not { } reason)
            {
                if (session.StatusSinceUtc is { } since && CardEnding.Decide(facts, since + CardEnding.Quiet) is not null)
                {
                    waiting.Add(since + CardEnding.Quiet);
                }

                continue;
            }

            // Last, since each reads a file: only a card about to be ended is asked.
            if (SomethingWaitsFor(sessionId) || Questions.Read(sessionId) is not null || HasMoreUnderWay(card, sessionId) || StepsFor([card]).FirstOrDefault() is not { } step)
            {
                continue;
            }

            _endedByThemselves.Add((sessionId, session.StartedUtc));
            _ = StopAsking.InBackground([(step, session.StartedUtc)], $"Asking {card.Title} to hand over and close…");

            string said = CardEnding.Text(reason);
            _stores.CardEvents.Append(new CardEvent(now, card.Key, said) { Kind = CardEventKind.AskedToEnd });
            TheseusLog.Information("{Workstream}: {Ending}", card.Key, said);
        }
    }

    /// <summary>
    /// Tells each idle card of an unattended project whose turn ended on a network or API error to carry on where it was
    /// (2.4 W2), after <see cref="TransportResume"/>'s growing delay and up to its cap. A sign-in or a usage limit is never
    /// tried again: only the owner can fix those. A card whose try is due later gives the time to look again.
    /// </summary>
    private void ResumeAfterTransportErrors(DateTimeOffset now, List<DateTimeOffset> waiting,
        List<(WorkstreamCardViewModel Card, LiveSessionViewModel Session)> idle, SessionFiles files)
    {
        IReadOnlyList<string> unattended = _settings.Read().UnattendedProjects;

        foreach ((WorkstreamCardViewModel card, LiveSessionViewModel session) in idle)
        {
            string sessionId = session.SessionId;

            if (!UnattendedProjects.IsOn(card.Workstream.Project, unattended)
                || Headless?.Holds(card.Key) == true)
            {
                continue;
            }

            if (files.TransportErrorOf(sessionId) is not { } errorUtc)
            {
                _transportTries.Remove(sessionId);

                continue;
            }

            (DateTimeOffset TriedForUtc, int Tries)? streak = _transportTries.TryGetValue(sessionId, out (DateTimeOffset TriedForUtc, int Tries) held) ? held : null;
            int tries = streak?.Tries ?? 0;

            if (TransportResume.NextTryUtc(errorUtc, streak) is not { } due)
            {
                continue;
            }

            if (due > now)
            {
                waiting.Add(due);

                continue;
            }

            if (SomethingWaitsFor(sessionId) || files.TransportErrorNow(sessionId) != errorUtc
                || StepsFor([card]).FirstOrDefault() is not { } step
                || !Tells.Queue(card.Key, card.Title, sessionId, TransportResume.Text, now))
            {
                continue;
            }

            _transportTries[sessionId] = (errorUtc, tries + 1);
            _ = Unwatched.Run($"Telling {card.Title} to carry on…", () =>
            {
                Wake(step, HandInMarker);

                return () => { };
            });

            string said = tries + 1 == TransportResume.Cap
                ? $"Told to carry on after a network error, the last of {TransportResume.Cap} tries; after this it waits for you"
                : $"Told to carry on after a network error, try {tries + 1} of {TransportResume.Cap}";
            _stores.CardEvents.Append(new CardEvent(now, card.Key, said) { Kind = CardEventKind.ToldToCarryOn });
            TheseusLog.Information("{Workstream}: {Resume}", card.Key, said);
        }
    }

    private List<(WorkstreamCardViewModel Card, LiveSessionViewModel Session)> IdleOnTheBoard() =>
        !RunsChecksItself || !HookInstallation.IsInstalled(SettingsFile()) ? []
        : [.. from card in Board.Cards
            where card.Lifecycle == SessionLifecycle.Idle
            let session = Sessions.Find(card.Workstream.LastSessionId)
            where string.Equals(session?.Status, "idle", StringComparison.OrdinalIgnoreCase) && !_unconfirmed.Contains(session.SessionId)
            select (card, session)];

    private bool SomethingWaitsFor(string session) => _stores.StopRequests.Waiting(session) is not null
        || _stores.StopRequests.Delivered(session) is not null || Tells.Waiting.Waiting(session) is not null;

    private bool IsLeftAlone(WorkstreamCardViewModel card, string session) =>
        MemberOf(card.Key) is null || IsHeld(card) || ProjectLeadKeys().Contains(card.Key) || Questions.Read(session) is not null
        || _stores.StopRequests.Waiting(session) is not null || _stores.StopRequests.Delivered(session) is not null || HasMoreUnderWay(card, session);

    private bool HasMoreUnderWay(WorkstreamCardViewModel card, string session) => Headless?.Holds(card.Key) == true
        || LockBook?.Snapshot().Any(ticket => ticket.SessionId == session && (ticket.EndsByItself || !ticket.IsHolder)) == true
        || Duties?.For(card.Key).Any(duty => !duty.IsEnded && !duty.IsPaused) == true
        || _stores.WorkflowActivity.Read(session)?.IsRunning(_clock.UtcNow) == true;

    private IdleSessions Idle => _idle ??= new IdleSessions(new IdleSessionsShell
    {
        Stores = _stores, Links = () => Chains?.AllLinks ?? [], Git = () => Git, Now = () => _clock.UtcNow, IsLeftAlone = IsLeftAlone,
        Tell = (card, session, text) => Tells.Queue(card.Key, card.Title, session, text, _clock.UtcNow),
        StepOf = card => StepsFor([card]).FirstOrDefault(), AskToStop = step => Ask(step), Wake = Wake,
        WorkOf = card => MemberOf(card.Key) is { } member && PrimaryBranchOf(member.Project) is { } primary
            && RowBranchOf(card.Workstream with { Project = member.Project, Slug = member.Slug }) is { } branch
            ? new MergedWork([card.Workstream.WorkingDirectory, .. card.Workstream.AddDirectories], branch, primary) : null,
        OffThread = read => ReadShown("Looking for finished work…", read),
    });

    private IReadOnlySet<string> ProjectLeadKeys() =>
        new ProjectLeads(_projectReads.Current.Select(reading => reading.File).OfType<ProjectFile>(), _settings.Read().ProjectLeads).Keys;
}
