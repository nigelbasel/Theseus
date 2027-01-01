using System.Windows.Input;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Model.Questions;
using Theseus.Model.Settings;

namespace Theseus.App.ViewModels;

/// <summary>
/// The whole-screen view of one project: where the project is in one sentence and six counts, then its pieces of work by
/// round under a heading for each state, or under their phases and objectives, beside a Properties pane that steps aside
/// in a narrow window. A refresh updates it in place, so what the owner has selected, filtered and folded stays.
/// </summary>
public sealed class ProjectViewModel : ObservableObject
{
    private const string NotReadYet = "This project has not been read yet";
    private const string NoLeadToAsk = "This project has no lead card to ask";
    private OverviewRequest? _overviewRequest;
    private ICommand _makeOverview = new UnavailableCommand(NotReadYet);
    private ICommand _askOverviewProse = new UnavailableCommand(NoLeadToAsk);
    internal const string AcceptSpecToolTip = "Pass this gate: asks first, naming the piece of work and the commit.";

    internal const string ViewSpecToolTip = "Read the spec, drawn, in its window; Accept spec… or Reject… there decides on the version on screen";

    public const string PaneHiddenNotice = "Properties hidden: the window is too narrow";

    public const string AddToProjectLabel = "Add to project…";

    public const int ShownWaitsLimit = 3;

    private readonly ISettingsStore _settings;
    private readonly ProjectViewPosition _position;
    private readonly ProjectViewFolds _folds;
    private readonly ProjectViewFilter _filter;
    private readonly ProjectViewNavigation _navigation;
    private ProjectViewEdits? _edits;
    private PropertiesViewModel _properties = PropertiesViewModel.Empty;
    private ProjectViewGrouping _grouping;
    private bool _isMeasures;
    private readonly ProjectViewPane _pane;
    private Theseus.Model.Reporting.Time.TimeSpent _time = Theseus.Model.Reporting.Time.TimeSpent.None;
    private Theseus.Model.Reporting.Time.TimeSpent _timeOnNoPiece = Theseus.Model.Reporting.Time.TimeSpent.None;

    private ProjectViewModel(string name, ISettingsStore settings, IProjectCommands actions, bool isPaneDocked)
    {
        Name = name;
        _settings = settings;
        Actions = actions;
        _position = new ProjectViewPosition(settings, name);
        _folds = new ProjectViewFolds(this, _position);
        _filter = new ProjectViewFilter(this, _position);
        _navigation = new ProjectViewNavigation(this, _position, _folds, _filter);

        TheseusSettings stored = settings.Read();
        _pane = new ProjectViewPane(this, settings, isPaneDocked);
        _grouping = stored.ProjectGrouping.GetValueOrDefault(name, ProjectViewGrouping.Objectives);
        Measures = new MeasuresViewModel(name) { Work = actions.Work };

        CollapseAllCommand = new Command(_ => _folds.SetAll(false));
        ExpandAllCommand = new Command(_ => _folds.SetAll(true));
        OpenWhatNeedsAttentionCommand = new Command(_ => _folds.OpenWhatNeedsAttention());
        ClearSelectionCommand = new Command(_ => _navigation.Escape(), _ => Selection is not null || IsFiltered, this);
        CloseOverlayCommand = new Command(_ => SetOverlay(false), _ => IsOverlayOpen, this);
        ShowAllWaitsCommand = new Command(_ => Respond([]), _ => HasMoreWaits, this);
        RespondToOthersCommand = new Command(_ => Respond(Overview.Others), _ => Overview.Others.Count > 0, this);
    }

    public event EventHandler<WaitsViewModel>? AllWaitsRequested;

    public string Name { get; }

    public string Title { get; internal set; } = string.Empty;

    public ProjectSummary Summary { get; internal set; } = null!;

    public ProjectOverview Overview { get; internal set; } = null!;

    public string Sentence => Overview.SentenceFor([.. Waits.Select(wait => wait.Item)]);

    public string? ClearUpNotice => Overview.ClearUpNotice;

    public ICommand UndoClearUpCommand => CommandFor(ProjectCommand.UndoClearVerifiers, () => Actions.UndoClearVerifiers(Name));

    public ICommand DismissClearUpCommand => CommandFor(ProjectCommand.DismissClearUp, () => Actions.DismissClearUp(Name));

    public ICommand CloseProjectCommand => CommandFor(ProjectCommand.CloseProject, () => Actions.CloseProject(Name));

    public ICommand ArchiveProjectCommand => CommandFor(ProjectCommand.ArchiveProject, () => Actions.ArchiveProject(Name));

    public ICommand MakeOverviewCommand => _makeOverview;

    public ICommand AskOverviewProseCommand => _askOverviewProse;

    internal OverviewRequest? OverviewRequest
    {
        get => _overviewRequest;
        set
        {
            _overviewRequest = value;
            _makeOverview = value is { } request
                ? CommandFor(ProjectCommand.MakeOverview, () => Actions.MakeOverview(request))
                : new UnavailableCommand(NotReadYet);
            _askOverviewProse = value is { } asked && LeadKey is { } lead
                ? CommandFor(ProjectCommand.AskOverviewProse, () => Actions.AskOverviewProse(asked, lead))
                : new UnavailableCommand(NoLeadToAsk);
        }
    }

    public Theseus.Model.Reporting.Time.TimeSpent Time
    {
        get => _time;
        internal set => Set(ref _time, value);
    }

    public Theseus.Model.Reporting.Time.TimeSpent TimeOnNoPiece
    {
        get => _timeOnNoPiece;
        internal set => Set(ref _timeOnNoPiece, value);
    }

    public string LeadText { get; internal set; } = string.Empty;

    public ICommand? FocusLeadCommand { get; internal set; }

    public string FocusLeadToolTip { get; internal set; } = string.Empty;

    public bool HasLead => LeadText.Length > 0;

    public ProjectStanding? Standing { get; internal set; }

    public string StandingText => Standing is { IsHeld: true } standing ? $"⏸ {standing.Hold}" : string.Empty;

    public bool IsHeld => Standing is { IsHeld: true };

    /// <summary>The project's cards not yet stopped, each with why and Stop now, while it is stopped or stopping.</summary>
    public IReadOnlyList<UnstoppedCardViewModel> Unstopped { get; internal set; } = [];

    public bool HasUnstopped => Unstopped.Count > 0;

    public ICommand? StartProjectCommand { get; internal set; }

    public string StartProjectLabel => IsHeld ? ProjectStanding.LetItRun : "Start the project";

    public ICommand? GoBackCommand => Actions.GoBack;

    public ICommand? GoForwardCommand => Actions.GoForward;

    public string WaitsHeading => $"◆ Waits for you ({Waits.Count})";

    public IReadOnlyList<WaitItemViewModel> Waits { get; internal set; } = [];

    public bool HasWaits => Waits.Count > 0;

    public IReadOnlyList<WaitItemViewModel> ShownWaits => [.. Waits.Take(ShownWaitsLimit)];

    public string MoreWaitsText => HasMoreWaits ? $"and {Waits.Count - ShownWaitsLimit} more" : string.Empty;

    public string MoreWaitsName => $"Show all {Waits.Count} lines of Waits for you";

    public bool HasMoreWaits => Waits.Count > ShownWaitsLimit;

    public ICommand ShowAllWaitsCommand { get; }

    public IReadOnlyList<WaitItemViewModel> OtherWaits { get; internal set; } = [];

    public string OthersText => Overview.Others.Count == 0
        ? string.Empty
        : $"Waits on others: {Overview.Others.Count}, on {Names([.. Overview.Others.Select(wait => wait.Who!).Distinct(StringComparer.OrdinalIgnoreCase)])}.";

    public ICommand RespondToOthersCommand { get; }

    public IReadOnlyList<WaitItemViewModel> NoPieceWaits => _position.Filter.Contains(StageNodeState.WaitingOnYou)
        ? [.. Waits.Where(wait => !AllNodes.Any(node => _filter.Concerns(wait.Item, node)))]
        : [];

    public bool HasNoPieceWaits => NoPieceWaits.Count > 0;

    public string LeadWaitsText => Overview.ForTheLead.Count == 0
        ? string.Empty
        : $"Waits on the lead{(LeadName is null ? string.Empty : $", {LeadName}")}: {string.Join(" ", Overview.ForTheLead)}";

    public string UnderwayText => Overview.Underway.Count == 0 ? string.Empty : $"Theseus is doing this itself: {string.Join(" ", Overview.Underway)}";

    public IReadOnlyList<PhaseCell> PhaseStrip => Overview.Phases;

    public IReadOnlyList<string> Tallies => Overview.Tallies;

    public IReadOnlySet<StageNodeState> Filter => _position.Filter;

    public string FilterText => !IsFiltered
        ? string.Empty
        : $"Showing: {string.Join(", ", Filter.Select(state => StageNodeStates.Word(state).ToLowerInvariant()))} "
          + $"({AllNodes.Count(_filter.InFilter)} of {AllNodes.Count()})"
          + (Filter.Contains(StageNodeState.WaitingOnYou) && _filter.WaitsWithNoBox is > 0 and var none
              ? $"; {none} more {(none == 1 ? "has" : "have")} no piece of work and {(none == 1 ? "is" : "are")} listed at the top"
              : string.Empty);

    public bool IsFiltered => Filter.Count > 0;

    public IReadOnlyList<StateCountViewModel> Counts { get; internal set; } = [];

    public string? ColourHex => Tabs.FirstOrDefault(tab => string.Equals(tab.Name, Name, StringComparison.OrdinalIgnoreCase))?.ColourHex;

    public static IReadOnlyList<LegendItemViewModel> Legend { get; } =
    [
        new(StageNodeState.Done), new(StageNodeState.WaitingOnYou), new(StageNodeState.Busy), new(StageNodeState.Stuck),
        new(StageNodeState.Checking), new(StageNodeState.ToDo),
    ];

    public IReadOnlyList<RoundViewModel> Rounds { get; internal set; } = [];

    public IReadOnlyList<RoundViewModel> ShownRounds => IsGroupedByFlow ? Rounds : [];

    public IEnumerable<RoundWorkGroupViewModel> WorkGroups => Rounds.SelectMany(round => round.Items);

    public IReadOnlyList<PieceNodeViewModel> Roots { get; internal set; } = [];

    public IEnumerable<PieceNodeViewModel> AllNodes => Roots.SelectMany(root => root.SelfAndDescendants);

    public IReadOnlyList<ProjectTabViewModel> Tabs { get; internal set; } = [];

    public ProjectTabViewModel? OpenTab
    {
        get => Tabs.FirstOrDefault(tab => tab.IsOpen);
        set
        {
            if (value is { IsOpen: false, OpenCommand: { } open } && open.CanExecute(null))
            {
                open.Execute(null);
            }
        }
    }

    public IReadOnlyList<SpecAtGate> WaitingSpecs { get; internal set; } = [];

    public ProjectViewGrouping Grouping => _grouping;

    public bool IsGroupedByFlow
    {
        get => !_isMeasures && _grouping == ProjectViewGrouping.Flow;
        set => Choose(value, ProjectViewGrouping.Flow);
    }

    public bool IsGroupedByObjectives
    {
        get => !_isMeasures && _grouping == ProjectViewGrouping.Objectives;
        set => Choose(value, ProjectViewGrouping.Objectives);
    }

    public bool IsMeasures
    {
        get => _isMeasures;
        set
        {
            if (value && !_isMeasures)
            {
                _isMeasures = true;

                // No work is drawn on Measures, so Properties would show something no longer on screen.
                Select(null);
                ReadMeasures();
            }

            RaiseViews();
        }
    }

    public bool IsShowingWork => !IsMeasures;

    public MeasuresViewModel Measures { get; }

    public IReadOnlyList<PieceNodeViewModel> FlowRoots => IsGroupedByFlow ? Roots : [];

    public IReadOnlyList<PhaseHeadingViewModel> Phases { get; internal set; } = [];

    public IReadOnlyList<ObjectiveHeadingViewModel> Unlisted { get; internal set; } = [];

    public IReadOnlyList<PhaseHeadingViewModel> ShownPhases => IsGroupedByObjectives ? Phases : [];

    public IReadOnlyList<ObjectiveHeadingViewModel> ShownUnlisted => IsGroupedByObjectives ? Unlisted : [];

    public IEnumerable<ObjectiveHeadingViewModel> AllObjectives => Phases.SelectMany(phase => phase.Objectives).Concat(Unlisted);

    public bool IsPaneDocked => _pane.IsDocked;

    public bool IsOverlayOpen => _pane.IsOverlayOpen;

    public ICommand CloseOverlayCommand { get; }

    public object? Selection => _position.Selection;

    public ObjectiveHeadingViewModel? SelectedObjective => Selection as ObjectiveHeadingViewModel;

    public string? SelectedCardKey => (Selection as PieceNodeViewModel ?? (Selection as StageNodeViewModel)?.Piece)?.Piece.Card?.Key;

    public PropertiesViewModel Properties
    {
        get => _properties;
        private set => Set(ref _properties, value);
    }

    public double PaneWidth => _pane.Width;

    public ICommand CollapseAllCommand { get; }

    public ICommand ExpandAllCommand { get; }

    public ICommand OpenWhatNeedsAttentionCommand { get; }

    public ICommand ClearSelectionCommand { get; }

    public ICommand? BackCommand { get; private set; }

    public IReadOnlyCollection<PieceNodeViewModel> SearchHits => _position.SearchHits;

    internal IProjectCommands Actions { get; private set; }

    internal string? LeadName { get; set; }

    internal string? LeadKey { get; set; }

    /// <summary>
    /// The view of a readable project: the one given, updated in place, when it shows the same project; a new one otherwise.
    /// </summary>
    public static ProjectViewModel Build(ProjectFileReading reading, IReadOnlyList<PieceOfWork> pieces, LinkStatus links,
        IReadOnlyList<ProjectTabViewModel> tabs, ISettingsStore settings, IProjectCommands actions, ICommand? back = null,
        ProjectViewEdits? edits = null, ProjectViewModel? previous = null, ProjectOverview? overview = null, string? lead = null)
    {
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(pieces);
        ArgumentNullException.ThrowIfNull(links);
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(actions);

        ProjectFile file = reading.File ?? throw new ArgumentException("Only a readable project has a view.", nameof(reading));
        ProjectViewModel view = previous is not null && string.Equals(previous.Name, file.Name, StringComparison.OrdinalIgnoreCase)
            ? previous
            : new ProjectViewModel(file.Name, settings, actions, previous?.IsPaneDocked ?? true);
        view.Update(new ProjectViewSource(reading, pieces, links, tabs, overview ?? ProjectOverview.For(file, pieces, links.Links, [], 0), lead),
            actions, edits, back);

        return view;
    }

    public void GoToObjective(string number) => _navigation.GoToObjective(number);

    public (Action Follow, string ToolTip)? LinkTarget(string token) => _navigation.LinkTarget(token ?? throw new ArgumentNullException(nameof(token)));

    internal (Action Follow, string ToolTip)? QuestionLinkTarget(QuestionCardCodes codes, string token) =>
        _navigation.QuestionLinkTarget(codes ?? throw new ArgumentNullException(nameof(codes)), token);

    public void GoToCard(string key) => _navigation.GoToCard(key);

    public PieceNodeViewModel? BoxOf(string key) => _navigation.BoxOf(key);

    /// <summary>The box the view is to scroll to once it is laid out; null when there is none.</summary>
    public object? ScrollTarget { get; private set; }

    internal void ScrollTo(object box)
    {
        ScrollTarget = box;
        Raise(nameof(ScrollTarget));
    }

    /// <summary>Takes what the view is to scroll to, so a later layout leaves where he scrolled alone.</summary>
    public object? TakeScrollTarget()
    {
        object? target = ScrollTarget;
        ScrollTarget = null;

        return target;
    }

    public void GoToPiece(string name) => _navigation.GoToPiece(name);

    public void GoTo(string? lens, string? selection) => _navigation.GoTo(lens, selection);

    public void ShowSearch(Func<PieceNodeViewModel, bool>? matches, Func<string, bool>? cardMatches = null, Func<PieceNodeViewModel, bool>? hides = null)
    {
        _filter.ShowSearch(matches, cardMatches);
        _filter.Hide(hides);
    }

    /// <summary>"4 pieces hidden" while the board's filter hides some here; empty otherwise.</summary>
    public string HiddenText => _filter.HiddenByBoard is > 0 and int hidden ? $"{hidden} {(hidden == 1 ? "piece" : "pieces")} hidden" : string.Empty;

    public void RevealSearch() => _navigation.RevealSearch();

    /// <summary>The piece of work selected, or the piece of the stage selected; null for neither.</summary>
    public PieceOfWork? SelectedPiece => _navigation.SelectedBox?.Piece;

    public bool IsOnASearchHit => _navigation.IsOnASearchHit;

    public void StepSearch(bool forward) => _navigation.StepSearch(forward);

    public void HighlightObjective(string? number) => _filter.Highlight(number);

    public void ToggleFilter(StageNodeState state, bool add) => _filter.Toggle(state, add);

    public WaitsViewModel WaitsWindow(bool openLater = false) =>
        new(Title, Waits, [.. Phases.SelectMany(phase => phase.Held)], OtherWaits) { IsLaterOpen = openLater };

    public void Respond(IEnumerable<WaitItem> concerned)
    {
        List<WaitItem> asked = (concerned ?? throw new ArgumentNullException(nameof(concerned))).ToList();
        AllWaitsRequested?.Invoke(this, WaitsWindow(openLater: asked.Count > 0 && asked.All(item => item.LaterPhase is not null)));
    }

    public void ShowTimes() => new ProjectViewTimes(this).Show(Actions.Times);

    public void Select(object? item) => _navigation.Select(item, reveal: true);

    public void Toggle(PieceNodeViewModel node) => _folds.Toggle(node ?? throw new ArgumentNullException(nameof(node)));

    public void PaneFits(bool fits) => _pane.Fits(fits, Actions.Notice);

    public void RememberPaneWidth(double width) => _pane.RememberWidth(width);

    public double ResetPaneWidth()
    {
        RememberPaneWidth(ProjectPaneWidth.Default);

        return PaneWidth;
    }

    internal void ToggleFold(IFoldable fold) => _folds.Toggle(fold);

    internal void Choose(bool chosen, ProjectViewGrouping grouping)
    {
        if (chosen)
        {
            _isMeasures = false;
        }

        if (chosen && grouping != _grouping)
        {
            _grouping = grouping;

            TheseusSettings settings = _settings.Read();
            _settings.Write(settings with { ProjectGrouping = new Dictionary<string, ProjectViewGrouping>(settings.ProjectGrouping) { [Name] = grouping } });

            // A heading is not drawn in the Flow, so Properties would show something no longer on screen.
            if (grouping == ProjectViewGrouping.Flow && Selection is PhaseHeadingViewModel or ObjectiveHeadingViewModel)
            {
                Select(null);
            }
        }

        RaiseViews();
    }

    internal void ShowWork()
    {
        if (_isMeasures)
        {
            _isMeasures = false;
            RaiseViews();
        }
    }

    // Unticking the chosen view is not a choice of another, so every one is raised and it stays ticked.
    private void RaiseViews()
    {
        RaiseEach(nameof(Grouping), nameof(IsGroupedByFlow), nameof(IsGroupedByObjectives), nameof(IsMeasures), nameof(IsShowingWork), nameof(FlowRoots), nameof(ShownRounds),
            nameof(ShownPhases), nameof(ShownUnlisted));

        // The toolbar's folding and What needs attention are greyed while Measures is shown.
        Actions.SelectionMoved();
    }

    internal void Selected(object? selection)
    {
        Properties = selection switch
        {
            PieceNodeViewModel piece => PropertiesViewModel.ForPiece(piece, Actions, _edits, Overview.OwnerNames),
            StageNodeViewModel stage => PropertiesViewModel.ForStage(stage, Actions, _edits, Overview.OwnerNames),
            PhaseHeadingViewModel phase => PropertiesViewModel.ForPhase(phase),
            ObjectiveHeadingViewModel objective => PropertiesViewModel.ForObjective(objective),
            _ => PropertiesViewModel.Empty,
        };
        SetOverlay(selection is not null && !IsPaneDocked);
        RaiseEach(nameof(Selection), nameof(SelectedObjective));
    }

    internal void FilterApplied()
    {
        if (Counts.Any(chip => chip.IsActive != Filter.Contains(chip.State)))
        {
            Counts = [.. Counts.Select(chip => chip with { IsActive = Filter.Contains(chip.State) })];
            Raise(nameof(Counts));
        }

        RaiseEach(nameof(Filter), nameof(FilterText), nameof(IsFiltered), nameof(HiddenText), nameof(NoPieceWaits), nameof(HasNoPieceWaits));
    }

    internal void SetOverlay(bool open) => _pane.SetOverlay(open);

    internal void RaiseEach(params string[] names)
    {
        foreach (string name in names)
        {
            Raise(name);
        }
    }

    private void Update(ProjectViewSource source, IProjectCommands actions, ProjectViewEdits? edits, ICommand? back)
    {
        ProjectViewRedraw redraw = new ProjectViewRedraw(this);
        object? selection = Selection;
        Actions = actions;
        _edits = edits;
        BackCommand = back;

        bool changed = new ProjectViewBuilder(this, _position, actions, edits).Fill(source);
        _filter.ReadWaits();
        _filter.Apply();
        _filter.Highlight(_position.HighlightedObjective);

        // A heading's counts can change with no box changing, so its Properties are always drawn again.
        if (changed || selection is PhaseHeadingViewModel or ObjectiveHeadingViewModel || !ReferenceEquals(_navigation.Find(selection), selection))
        {
            _navigation.Select(selection, reveal: false);
        }

        ShowTimes();
        redraw.Tell();
        ReadMeasures();
    }

    private void ReadMeasures()
    {
        if (IsMeasures && OverviewRequest is { } shown)
        {
            _ = Measures.ReadAsync(shown.Pieces, Actions.SentBack);
        }
    }

    private ICommand CommandFor(ProjectCommand command, Action run) =>
        Actions.WhyNot(command) is { } reason ? new UnavailableCommand(reason) : new Command(_ => run());

    private static string Names(IReadOnlyList<string> names) =>
        names.Count <= 2 ? string.Join(" and ", names) : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}";
}
