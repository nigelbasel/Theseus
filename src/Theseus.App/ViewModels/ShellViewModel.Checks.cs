using System.IO;
using Theseus.Model.Diagnostics;
using Theseus.Model.Domain;
using Theseus.Model.Launching;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Model.Running;

namespace Theseus.App.ViewModels;

/// <summary>
/// Review and tests on every coding step: when a step says it is ready, Theseus starts its Review and Tests cards itself,
/// and when both have recorded a pass, tells the step to finish or what to fix.
/// </summary>
public sealed partial class ShellViewModel : Theseus.App.Services.ICheckLog
{
    private readonly StepCheckRecordBook _checkRecords = new();
    private BoardCheckCards? _checkCards;

    /// <summary>The run ledger, read with the project stores. Set by the app.</summary>
    public IRunLedger? RunLedger { get; set; }

    /// <summary>
    /// Whether Theseus starts review and tests itself, and ends finished sessions. Set by the app alone: a view model built
    /// by a test or a tool that reads the window never starts or ends a session.
    /// </summary>
    public bool RunsChecksItself { get; set; }

    /// <summary>Shows a checklist confirmation, returning the keys ticked, or null when cancelled. Set by the app.</summary>
    public Func<ChecklistViewModel, IReadOnlyList<string>?>? AskChecklist { get; set; }

    /// <summary>Every step's check records, shared with the tools that write them.</summary>
    public StepCheckRecordBook CheckRecords => _checkRecords;

    /// <summary>The steps' Review and Tests cards on the board. On the UI thread.</summary>
    public BoardCheckCards CheckCards => _checkCards ??= new BoardCheckCards(Board, _plans, () => [.. Chains?.TakenKeys ?? []], Refresh, Started,
        workstream => { StartRefusals.Forget(workstream.Key); StartMany([workstream], startMode: StartMode.Fresh, explain: false, trigger: "ReviewAndTests"); },
        workstream => _launcher.Impediment ?? StartRefusals.WhyNot(workstream, _settings.Read(), ProjectTitle)
            ?? (_heldForInputs.Any(held => held.Key == workstream.Key) ? "it waits for what a link is to hand it" : null), TellStep, LeadOf, (key, text) => { TellKey(key, text); _ = Board.Card(key) is { } card ? Idle.WakeToRead(card) : null; }, PauseStep, SetFlags, () => _clock.UtcNow);

    /// <summary>Start again and Clear the pass on a step whose review and tests are stalled. Set by the app.</summary>
    public StalledChecks? StalledChecks { get; set; }

    /// <summary>The owner's ways out of review and tests that did not settle. Set by the app.</summary>
    public StuckChecks? StuckChecks { get; set; }

    public StuckChecks StuckChecksAsking(Action<string> ask) =>
        new(Board.Card, CheckStepOf, CheckRecords, key => CheckHolds.OnceLifted(key), SetFlags, ask,
            () => Theseus.Model.Stopping.HookInstallation.IsInstalled(SettingsFile()), Deliver, (card, text) => StartWith(card, text), card => BeginStop(CardSteps(card)), this, Say);

    /// <summary>How many commits a step has had since its last pass, by its card's key, or null when not known; set by the app.</summary>
    public Func<string, int?> CommitsSinceChecked { get; set; } = _ => null;

    /// <summary>Whether a step's work is over, by its card's key, so its checks ask nothing of the owner; set by the app.</summary>
    public Func<string, bool> IsWorkOver { get; set; } = _ => false;

    /// <summary>A building card's coding step in a project that reads, or null. Safe to call from any thread.</summary>
    public CheckStepFacts? CheckStepOf(Workstream builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (builder.Role != WorkstreamRole.None || _projectReads.Members.Of(builder.Key) is not { } member
            || ProjectReadingOf(member.Project) is not { IsReadable: true, Folder: { } home, File: { } file } reading
            || file.ObjectiveOf(member.Slug) is not { } objective)
        {
            return null;
        }

        WorkstreamArtefacts artefacts = reading.Artefacts.GetValueOrDefault(member.Slug) ?? WorkstreamArtefacts.NotStarted(member.Slug);

        return StageCalculator.PipelineFor(objective.Pipelines, artefacts.Files) is PipelineKind.Feature or PipelineKind.Bug
            ? new CheckStepFacts(builder.Key, builder.Title, member.Slug, Path.Combine(home, WorkstreamArtefacts.WorkFolder, member.Slug),
                file.PrimaryBranch ?? string.Empty, string.Empty, _clock.UtcNow) { Project = member.Project, Branch = RowBranchOf(builder with { Project = member.Project, Slug = member.Slug }) }
            : null;
    }

    /// <summary>A card's checks as its report carries them, or null when it has none. Safe to call from any thread.</summary>
    public string? ChecksSummaryOf(string cardKey) =>
        _projectReads.Members.Of(cardKey) is { } member && ProjectReadingOf(member.Project) is { IsReadable: true, Folder: { } home }
        && _checkRecords.Of(Path.Combine(home, WorkstreamArtefacts.WorkFolder, member.Slug)).Read() is { HasAny: true } checks
            ? checks.Summary
            : null;

    /// <summary>What keeps Theseus from starting a building card's review and tests now, naming the card or its project, or null. On the UI thread.</summary>
    public string? ChecksHoldOf(string builder) => CheckHolds.Of(builder);

    private CheckHolds CheckHolds =>
        new(Board, _settings.Read(), RunsChecksItself, () => _launcher.CanLaunch ? null : _launcher.Impediment ?? "it cannot launch.", ProjectTitle);

    /// <summary>
    /// A building card's project's holdout folder, by the card's key, for its Tests card: made when it is the default, or
    /// empty when it has none. Off the UI thread, since making it runs git.
    /// </summary>
    public string HoldoutFolderOf(string builder) =>
        _projectReads.Members.Of(builder) is { } member && _holdouts.LocationOfProject(member.Project) is { IsMissing: false } location
        && !string.IsNullOrWhiteSpace(location.Folder) && (!location.IsDefault || location.Ensure()) ? location.Folder : string.Empty;

    /// <summary>When a running card was last handed more work, or null. Safe to call from any thread.</summary>
    public DateTimeOffset? LastHandedWorkUtc(string key) =>
        _stores.CardEvents.For(key).Where(each => each.Kind == CardEventKind.HandedIn).Select(each => (DateTimeOffset?)each.AtUtc).Max();

    // Told, and started with it when it is stopped and nobody holds it, so it acts on what it is told.
    private bool TellStep(WorkstreamCardViewModel card, string text, bool start)
    {
        bool running = start ? GiveNext(card, text) : Tell(card, text);

        bool canStart = start && !running && !card.IsLive && !IsHeld(card) && RunsChecksItself;

        return running || (canStart && StartForSession([card.Workstream], "ReviewAndTests") is null);
    }

    private string? LeadOf(string builder) =>
        _projectReads.Members.Of(builder) is { } member && ProjectReadingOf(member.Project)?.File is { } file
            ? ProjectLead.KeyOf(file, _settings.Read().ProjectLeads) : null;

    private void PauseStep(WorkstreamCardViewModel card, string reason)
    {
        SetFlags(card, card.Workstream.Pause(BoardCheckCards.Pauser, reason));

        if (card.IsLive)
        {
            BeginStop(CardSteps(card));
        }
    }

    // What the owner held is not started by Theseus: paused, blocked, archived or stopped by him, or in a project he stopped.
    private bool IsHeld(WorkstreamCardViewModel card) =>
        card.Workstream.PausedBy is not null || new HeldCard(_settings.Read()).HoldsWaitsOf(card.Workstream);

    /// <summary>
    /// Whether a verifier cannot run under today's rules: its brief predates Checks lines, or no scenario names its build.
    /// Clear up verifiers… takes it.
    /// </summary>
    private bool IsObsolete(WorkstreamCardViewModel card) =>
        card.Workstream.Role == WorkstreamRole.Verifier && !card.IsLive
        && (!card.Workstream.Prompt.Contains(VerifierBrief.ChecksMarker, StringComparison.Ordinal)
            || (SubjectOf(card.Key) is { } subject && Board.Card(subject) is { } build && _holdouts.Names(build.Workstream) == false));

    // The card a verifier checks: its latest active report-back link's other end.
    private string? SubjectOf(string verifier) =>
        (Chains?.AllLinks ?? []).Where(link => link.IsActive && link.Kind == LinkKind.ReportsBack
                                               && string.Equals(link.From, verifier, StringComparison.OrdinalIgnoreCase))
            .OrderBy(link => link.CreatedUtc).LastOrDefault()?.To;

    /// <summary>"Leave it paused" on a paused card's question: recorded, and the question is not asked again for this pause.</summary>
    public void LeavePaused(string cardKey, DateTimeOffset pausedUtc)
    {
        if (_stores.LeftPaused.IsLeft(cardKey, pausedUtc))
        {
            return;
        }

        _stores.LeftPaused.Leave(cardKey, pausedUtc);
        _stores.OwnerEvents.Add(new OwnerEvent(cardKey, "The owner chose to leave you paused.", _clock.UtcNow));
        Notice = $"{Board.Card(cardKey)?.Title ?? cardKey} stays paused.";
        Refresh();
    }

    // Whether a card's session is now starting, queued or running.
    internal bool Started(string key) =>
        Board.Card(key) is { IsLive: true } || IsStarting(key) || Headless?.Holds(key) == true;

    // The headless runs' and paused cards' waits, less a pause the owner chose to leave.
    private List<WaitItem> HeadlessWaitsOf(ProjectFileReading reading, IEnumerable<WorkstreamCardViewModel> cards) =>
    [
        .. HeadlessWaits.ForProject(reading.Name, cards.Select(card => card.Workstream), _projectReads.Current, key => Headless?.StateOf(key))
            .Where(wait => !(wait is { Kind: WaitKind.ResetBreaker, CardKey: { } key, Since: { } since }
                             && _stores.LeftPaused.IsLeft(key, since))),
    ];

    void Theseus.App.Services.ICheckLog.Did(string builder, string what) =>
        TheseusLog.Information("Review and tests for {Builder}: {What}", builder, what);

    void Theseus.App.Services.ICheckLog.Failed(string builder, Exception exception) =>
        TheseusLog.Error(exception, "Review and tests for {Builder} could not go on", builder);
}
