using System.Globalization;
using System.IO;
using Theseus.App.Services;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Markdown;
using Theseus.Model.Projects;
using Theseus.Model.Projects.UseCases;

namespace Theseus.App.ViewModels;

/// <summary>
/// Where reports are read and decided. Each opens in the Report window; the gate rule says whether the user decides it
/// there or Theseus accepts it between steps. A report the user accepts ticks what it delivered and marks
/// the objective Done once every criterion is ticked; sending a report or a spec back needs a reason, which goes to the card as its next instruction.
/// On the UI thread.
/// </summary>
public sealed class ReportDesk
{
    private const string Report = "report";
    private readonly ReportDeskShell _shell;
    private readonly SentBackBook _sentBack;
    private readonly ReportGate _gate = new();
    private readonly PressesOnce _opening;

    /// <summary>Creates the desk over what it asks of the shell and the send-backs it keeps.</summary>
    public ReportDesk(ReportDeskShell shell, SentBackBook sentBack)
    {
        _shell = shell ?? throw new ArgumentNullException(nameof(shell));
        _sentBack = sentBack ?? throw new ArgumentNullException(nameof(sentBack));
        _opening = new PressesOnce(shell.InBackground, shell.Log);
    }

    /// <summary>Shows a Report window. Set by the app; null leaves the report opened in its editor.</summary>
    public Action<ReportWindowViewModel>? Show { get; set; }

    /// <summary>Asks for the user's reason; null when cancelled. Set by the app.</summary>
    public Func<ReasonAsked, string?>? AskReason { get; set; }

    /// <summary>The user's notes on passages, or null to keep none.</summary>
    public PassageNoteBook? Notes { get; init; }

    /// <summary>The user's notes on a spec or rule.</summary>
    public PassageNotesViewModel NotesOn(SpecAtGate spec) => new(Notes, NameOf(spec));

    /// <summary>Where projects' overview reports are made and shown; set by the app.</summary>
    public OverviewDesk? Overviews { get; set; }

    /// <summary>What a card shows until it reports again, or null.</summary>
    public string? SentBackLine(string cardKey) => _sentBack.Of(cardKey)?.CardLine;

    /// <summary>Everything the user sent back, oldest first. Reads a file, so it is called in the background.</summary>
    public IReadOnlyList<SentBack> SentBackHistory() => _sentBack.History();

    /// <summary>Opens the report on a link in the Report window.</summary>
    public void Open(string linkId)
    {
        if (_shell.Links().FirstOrDefault(link => link.Id == linkId) is not { LatestReport: { } report } link)
        {
            return;
        }

        if (Show is not { } show)
        {
            _shell.OpenFile(report.Document);

            return;
        }

        IReadOnlyList<Link> links = _shell.Links();
        string title = _shell.TitleOf(link.From);

        _ = _opening.Run(linkId, $"Reading {title}'s report…", () =>
        {
            ReportToRead toRead = ToRead(link, report, links);

            return () =>
            {
                ReportWindowViewModel model = new(toRead, Accept, SendBack, _shell.OpenFile) { Notes = new PassageNotesViewModel(Notes, link.Id), Work = _shell.Work };
                show(model);
                _ = model.LoadAsync(Read);
            };
        }, why => _shell.Notice($"{title}'s report could not be opened: {why}"));
    }

    /// <summary>Whether the user is the one to accept the report on a link: the board lists it for him only then.</summary>
    public bool IsOwnersToAccept(Link link) => GateOf(link) == ReportGateKind.Owner;

    /// <summary>A card has reported: its send-back is answered, and Theseus accepts what the gate rule gives it.</summary>
    public void Reported(string cardKey)
    {
        _sentBack.Answered(cardKey);
        ChecksPassed(cardKey);
    }

    /// <summary>A spec or rule the card wrote was accepted: a spec or rule sent back is answered.</summary>
    public void SpecAccepted(string? cardKey)
    {
        if (cardKey is not null && _sentBack.Of(cardKey) is { What: not Report })
        {
            _sentBack.Answered(cardKey);
        }
    }

    /// <summary>A pass of the card's checks finished: its report waiting on them is accepted if they now agree.</summary>
    public void ChecksPassed(string cardKey)
    {
        foreach (Link link in _shell.Links().Where(link => link.IsActive && Same(link.From, cardKey) && IsPending(link)).ToList())
        {
            if (GateOf(link) != ReportGateKind.Theseus)
            {
                continue;
            }

            string? text = link.LatestReport is { } report ? Read(report.Document) : null;

            if (_shell.DiagramFaultsIn is { } faultsIn && text is not null
                && MarkdownParser.Blocks(text).Any(block => block.Kind == MarkdownBlockKind.Diagram))
            {
                _ = AcceptWhenDiagramsDrawAsync(cardKey, link, faultsIn(text));
            }
            else
            {
                AcceptBetweenSteps(cardKey, link);
            }
        }
    }

    // A broken diagram never blocks the user, but Theseus does not accept on the user's behalf a report whose diagrams do not draw;
    // when they cannot be checked here, the report is accepted as if it had none.
    private async Task AcceptWhenDiagramsDrawAsync(string cardKey, Link link, Task<IReadOnlyList<DiagramFault>> checking)
    {
        IReadOnlyList<DiagramFault> faults;

        try
        {
            faults = await checking;
        }
        catch (Exception failed) when (failed is DiagramDrawingUnavailableException or IOException or UnauthorizedAccessException)
        {
            faults = [];
        }

        if (faults.Count > 0)
        {
            _shell.Notice($"{_shell.TitleOf(cardKey)}'s report was not accepted between steps: {faults[0].Sentence}");

            return;
        }

        AcceptBetweenSteps(cardKey, link);
    }

    private void AcceptBetweenSteps(string cardKey, Link link)
    {
        if (_shell.AcceptBetweenSteps(link.Id) is { } refusal)
        {
            _shell.Notice($"{_shell.TitleOf(cardKey)}'s report was not accepted between steps: {refusal}");
        }
    }

    public void Confirmed(Link link)
    {
        ArgumentNullException.ThrowIfNull(link);

        if (link.Kind != LinkKind.ReportsBack || link.LatestReport is not { } report || PlaceOf(link.From) is not { Objective: { } objective } place)
        {
            return;
        }

        int left = objective.Criteria.Count - objective.TickedCount;

        if (link.SatisfiedBy == LinkBook.AcceptedBetweenSteps)
        {
            Said(link, objective, left, [], []);

            return;
        }

        TickInBackground(link, report, place.Project, objective, left);
    }

    private async void TickInBackground(Link link, LinkReport report, string project, ProjectObjective objective, int left) =>
        await _shell.InBackground("Ticking what the report delivered…", () =>
        {
            string text = Read(report.Document) ?? string.Empty;
            (string ticked, int? notTicked, IReadOnlyList<ChangedCriterion> changed) = TickDelivered(project, objective, report, text);
            bool isUnreadable = new DeliveredCriteria(text).IsUnreadable;

            return () =>
            {
                List<string> said = [];

                if (isUnreadable)
                {
                    said.Add($"{_shell.TitleOf(link.From)}'s report was accepted, but its Delivers line cannot be read, so nothing was ticked: {report.Document}");
                }

                if (!isUnreadable || notTicked is not > 0)
                {
                    said.Add(ticked);
                }

                Said(link, objective, notTicked ?? left, said, changed);
            };
        });

    private void Said(Link link, ProjectObjective objective, int left, List<string> said, IReadOnlyList<ChangedCriterion> changed)
    {
        string leftToTheUser = changed.Count == 0
            ? string.Empty
            : $" The plan is not as it was when you reported, so these were left for the user to tick, and are not yours to do again: {string.Join("; ", changed)}.";

        if (left > 0 && IsToCarryOn(link, objective))
        {
            said.Add(_shell.Deliver(link.From,
                $"The user accepted your report. Objective {objective.Number} still has unticked criteria, and no other card is working on it: carry on from your handover.{leftToTheUser}"));
        }

        if (said.Count > 0)
        {
            _shell.Notice(string.Join(" ", said));
        }
    }

    private (string Said, int? NotTicked, IReadOnlyList<ChangedCriterion> Changed) TickDelivered(string project, ProjectObjective objective, LinkReport report, string text)
    {
        try
        {
            AcceptedReportOutcome outcome = new AcceptReport(_shell.ChangeProject, _shell.PieceEvents())
                .Accepted(project, objective.Number, report.Document, text, DateOnly.FromDateTime(_shell.Now().LocalDateTime), report.Delivered);
            string ticked = outcome.Ticks.Ticked.Count.ToString(CultureInfo.InvariantCulture);
            string missing = outcome.Ticks.NotFound.Count == 0
                ? string.Empty
                : $" project.md has no criterion {string.Join(", ", outcome.Ticks.NotFound)}, which the report names.";
            string changed = outcome.Ticks.Changed.Count == 0
                ? string.Empty
                : $" Not ticked, since they are not as they were when the report was filed: {string.Join("; ", outcome.Ticks.Changed)}. Tick by hand what the report did meet.";
            string byNumber = report.Delivered is null && outcome.Ticks.Ticked.Count > 0
                ? " The report was filed without its criteria's wording, so they were ticked by number alone: check them if the plan has changed."
                : string.Empty;

            return ((outcome.IsDone
                ? $"Objective {objective.Number} is Done; {ticked} of its criteria ticked from the report."
                : $"{ticked} of objective {objective.Number}'s criteria ticked from the report; it is not marked Done while {outcome.NotTicked.ToString(CultureInfo.InvariantCulture)} {(outcome.NotTicked == 1 ? "is" : "are")} not ticked.") + missing + changed + byNumber,
                outcome.NotTicked, outcome.Ticks.Changed);
        }
        catch (Exception refused) when (refused is ProjectEditRefusedException or IOException or UnauthorizedAccessException)
        {
            return ($"The report was accepted, but objective {objective.Number} could not be marked Done: {refused.Message}", null, []);
        }
    }

    private bool IsToCarryOn(Link link, ProjectObjective objective) =>
        link.SatisfiedBy != LinkBook.AcceptedBetweenSteps
        && _shell.RoleOf(link.From) == WorkstreamRole.None
        && !objective.Workstreams.Any(row => !Same(row.Workstream, link.From) && _shell.IsRunning(row.Workstream));

    /// <summary>Sends a spec or rule back to the card that wrote it; what was done, for the window.</summary>
    public string SendBackSpec(SpecAtGate spec, string reason)
    {
        ArgumentNullException.ThrowIfNull(spec);

        return SendBackTo(_shell.CardOfPiece(spec.Project, spec.Slug), spec.IsRule ? "rule" : "spec", reason, null, (spec.Project, spec.Slug));
    }

    /// <summary>The specs, and bugs' rules, sent back to a card, oldest first; a report's reasons are kept with its link.</summary>
    public IEnumerable<SentBack> SpecsSentBack(string cardKey) =>
        _sentBack.History().Where(sent => sent.What != "report" && string.Equals(sent.CardKey, cardKey, StringComparison.OrdinalIgnoreCase));

    /// <summary>Sends a report back without its window, with the notes already made on its present version, and says what was done.</summary>
    public Task SendBackUnread(string linkId, string typed) => _shell.InBackground("Sending the report back…", () =>
    {
        string? text = _shell.Links().FirstOrDefault(link => link.Id == linkId)?.LatestReport is { } report ? Read(report.Document) : null;

        return () => _shell.Notice(SendBackWithNotes(linkId, typed, text is null ? null : SpecIdentity.Hash(text)));
    });

    private string SendBackWithNotes(string linkId, string typed, string? version)
    {
        IReadOnlyList<PassageNote> made = version is null ? [] : Notes?.Unsent(linkId, version) ?? [];
        SendBackOutcome outcome = SendBack(linkId, new SendBackReason(typed, made).Text);

        if (outcome.Refusal is { } refusal)
        {
            return $"The report was not sent back: {refusal}";
        }

        if (version is not null)
        {
            Notes?.Sent(linkId, version, made);
        }

        return version is null && Notes?.HasUnsent(linkId) == true
            ? $"Sent back, without the notes you made on the report, since it could not be read. The notes are kept. {outcome.Told}"
            : $"Sent back. {outcome.Told}";
    }

    /// <summary>The reason a spec goes back with without its window: what was typed and the notes already made on this version, which are then sent.</summary>
    public string WithNotes(SpecAtGate spec, string typed)
    {
        ArgumentNullException.ThrowIfNull(spec);

        IReadOnlyList<PassageNote> made = Notes?.Unsent(NameOf(spec), spec.ContentHash) ?? [];
        Notes?.Sent(NameOf(spec), spec.ContentHash, made);

        return new SendBackReason(typed, made).Text;
    }

    private static string NameOf(SpecAtGate spec) => $"{spec.Project}/{spec.Slug}";

    private string? Accept(string linkId) => _shell.Confirm(linkId);

    private SendBackOutcome SendBack(string linkId, string reason)
    {
        if (_shell.Links().FirstOrDefault(link => link.Id == linkId) is not { } link)
        {
            return new SendBackOutcome("That link is no longer on the board.", string.Empty);
        }

        if (_shell.Reject(linkId, reason) is { } refusal)
        {
            return new SendBackOutcome(refusal, string.Empty);
        }

        return new SendBackOutcome(null, SendBackTo(link.From, Report, reason, link.To, StepOf(link.From)));
    }

    private string SendBackTo(string? cardKey, string what, string reason, string? alsoTold, (string Project, string Slug)? step)
    {
        if (cardKey is null)
        {
            return "No card works it, so no session was told.";
        }

        SentBack sent = new(cardKey, what, reason, _shell.Now(), step?.Project, step?.Slug);
        _sentBack.Add(sent);

        if (alsoTold is not null)
        {
            _shell.LogFor(alsoTold, sent.Notice(_shell.TitleOf(cardKey)));
        }

        return _shell.Deliver(cardKey, sent.Instruction);
    }

    private ReportToRead ToRead(Link link, LinkReport report, IReadOnlyList<Link> links)
    {
        string title = _shell.TitleOf(link.From);
        string? gate = link.SatisfiedUtc is { } satisfied
            ? $"Accepted {satisfied.ToLocalTime():d MMM HH:mm} ({link.SatisfiedBy})."
            : link.ReportIsRejected
                ? $"Sent back: {link.Rejection?.Reason}"
                : GateOf(link, links) switch
                {
                    ReportGateKind.AfterChecks => "Theseus accepts it once its review and tests converge.",
                    ReportGateKind.Theseus => "Theseus accepts it: a report between steps.",
                    _ => null,
                };
        ProjectObjective? finished = link.Kind == LinkKind.ReportsBack && PlaceOf(link.From) is { Objective: { } objective }
                                     && _gate.IsFinished(link, objective, links)
            ? objective
            : null;
        IReadOnlyList<string> steps = finished is null
            ? [link.From]
            : [.. finished.Workstreams.Select(row => row.Workstream).Distinct(StringComparer.OrdinalIgnoreCase)];
        IReadOnlyList<string> checks = finished is null
            ? [.. new[] { _shell.ChecksUnsettled(link.From), _shell.ChecksRecorded(link.From) }.OfType<string>()]
            : [.. steps
                .Select(step => _shell.ChecksSummaryOf(step) is { } summary
                    ? $"{_shell.TitleOf(step)}: {summary}. {_shell.ChecksUnsettled(step)}".TrimEnd() + $" {_shell.ChecksRecorded(step)}".TrimEnd()
                    : null)
                .OfType<string>()];

        IReadOnlyList<string> verifiers = [.. steps.Where(step => _shell.RoleOf(step) == WorkstreamRole.Verifier)];
        IReadOnlyList<string> figures = finished is null
            ? [.. new[] { _shell.ChecksSummaryOf(link.From) }.OfType<string>(), .. checks]
            : checks;
        IReadOnlyList<ReportedCriterion> criteria = report.Delivered
            ?? (_shell.MemberOf(link.From) is { } writer && _shell.ReadingOf(writer.Project) is { File: { } file } ? new PlanCriteria(file).All : []);

        return new ReportToRead(link.Id, title, report.Document, gate, checks)
        {
            TicksCriteria = finished is not null,
            Summary = text => new ReportSummary(text, criteria, [.. figures, .. verifiers.SelectMany(ScenariosRecorded)]),
            CriteriaWarning = gate is null && link.Kind == LinkKind.ReportsBack && _shell.MemberOf(link.From) is { } member && _shell.ReadingOf(member.Project) is { File: { } plan }
                ? text => WarningOf(report, plan, text)
                : null,
        };
    }

    private IReadOnlyList<string> ScenariosRecorded(string card)
    {
        IReadOnlyList<RecordedScenario> recorded = new RecordedRuns(_shell.RunsOf(card)).Scenarios;

        return recorded.Count == 0
            ? ["Theseus recorded no run of a hidden scenario, so every verdict in this report is the session's word."]
            : [.. recorded.Select(scenario => $"Theseus recorded the hidden scenario {scenario.Name}: {scenario.Words}."),
                "A scenario in this report that is not named here is the session's word."];
    }

    private static string? WarningOf(LinkReport report, ProjectFile plan, string text)
    {
        IReadOnlyList<DeliveredCriterion> named = new DeliveredCriteria(text).Criteria;

        if (report.Delivered is null)
        {
            return named.Count == 0 ? null
                : "This report was filed without its criteria's wording, so accepting it ticks them by number alone: check them if the plan has changed since.";
        }

        CriteriaAsReported asReported = new(report.Delivered, new PlanCriteria(plan).All);
        List<ChangedCriterion> changed = [.. named.Select(asReported.ChangeOf).OfType<ChangedCriterion>()];

        return changed.Count == 0 ? null : $"Accepting this report does not tick, since they are not as they were when it was filed: {string.Join("; ", changed)}.";
    }

    private ReportGateKind GateOf(Link link) => GateOf(link, _shell.Links());

    private ReportGateKind GateOf(Link link, IReadOnlyList<Link> links)
    {
        if (link.Kind != LinkKind.ReportsBack || PlaceOf(link.From) is not { } place)
        {
            return ReportGateKind.Owner;
        }

        bool coding = _shell.CheckStepOf(link.From) is not null;
        bool converged = coding && _shell.ChecksConverged(link.From);

        return _gate.Of(link, place.Objective, links, coding, converged, coding && _shell.ChecksUnsettled(link.From) is not null);
    }

    private (string Project, ProjectObjective? Objective)? PlaceOf(string cardKey) =>
        _shell.MemberOf(cardKey) is { } member && _shell.ReadingOf(member.Project) is { File: { } file }
            ? (member.Project, file.ObjectiveOf(member.Slug))
            : null;

    private (string Project, string Slug)? StepOf(string cardKey) =>
        _shell.MemberOf(cardKey) is { } member ? (member.Project, member.Slug) : null;

    private static bool IsPending(Link link) => link.LatestReport is not null && link.SatisfiedUtc is null && !link.ReportIsRejected;

    private static string? Read(string path) => new ReadableText().Of(path);

    private static bool Same(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);
}
