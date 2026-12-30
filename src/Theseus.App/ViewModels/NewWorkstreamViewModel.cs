using System.Collections.ObjectModel;
using System.IO;
using Theseus.Model.Abstractions;
using Theseus.Model.Board;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Proposals;

namespace Theseus.App.ViewModels;

/// <summary>Creates a workstream from scratch and optionally starts it straight away.</summary>
public sealed class NewWorkstreamViewModel : ObservableObject
{
    private readonly ISessionPlanFiles _plans;
    private readonly ITabColourAllocator _colours;
    private readonly Func<IReadOnlyList<string>> _stages;
    private readonly Func<IReadOnlyList<string>> _areas;
    private readonly Action<NewWorkstream> _created;
    private readonly Func<IReadOnlyCollection<string>> _takenKeys;
    private IReadOnlyList<string> _taken = [];
    private readonly Func<string> _briefFolderName;

    private string _title = string.Empty;
    private string _workingDirectory = string.Empty;
    private string _prompt = string.Empty;
    private string _colourHex = string.Empty;
    private string _stage = string.Empty;
    private string _area = string.Empty;
    private bool _startNow = true;
    private bool _isOpen;
    private bool _isMaking;
    private string? _intoProject;
    private string _whyNotMade = string.Empty;
    private Workstream? _parent;
    private bool _reportBack;

    /// <summary>Creates the composer.</summary>
    /// <param name="plans">Where the new plan file is written.</param>
    /// <param name="colours">Chooses the workstream's permanent colour.</param>
    /// <param name="stages">The board's columns, offered as the cell to create it in.</param>
    /// <param name="areas">The board's rows, likewise.</param>
    /// <param name="created">Called with the new workstream, where it goes, and whether to start it.</param>
    /// <param name="takenKeys">
    /// Keys no new card may have although no plan file holds them: those of deleted cards that links
    /// still name, so a new card with an old title inherits none of the old card's links.
    /// </param>
    /// <param name="briefFolderName">The board's brief folder, relative to the working directory.</param>
    public NewWorkstreamViewModel(
        ISessionPlanFiles plans,
        ITabColourAllocator colours,
        Func<IReadOnlyList<string>> stages,
        Func<IReadOnlyList<string>> areas,
        Action<NewWorkstream> created,
        Func<IReadOnlyCollection<string>>? takenKeys = null,
        Func<string>? briefFolderName = null)
    {
        _takenKeys = takenKeys ?? (() => []);
        _briefFolderName = briefFolderName ?? (() => BriefFolder.DefaultName);
        _plans = plans;
        _colours = colours;
        _stages = stages;
        _areas = areas;
        _created = created;

        OpenCommand = new Command(_ => Open(), _ => WhyItCannotOpen is null, this);
        CloseCommand = new Command(_ => IsOpen = false);
        CreateCommand = new AsyncCommand(_ => CreateAsync(), CouldNotCreate, _ => CanCreate, this);
    }

    /// <summary>Shows the composer with a fresh, empty workstream.</summary>
    public Command OpenCommand { get; }

    /// <summary>Hides the composer without creating anything.</summary>
    public Command CloseCommand { get; }

    /// <summary>Closes and makes the card in the background; the composer comes back, as it was, when that fails.</summary>
    public AsyncCommand CreateCommand { get; }

    /// <summary>The plans as last read, which the suggestions come from; null before any reading. Unset, they are read in place.</summary>
    public Func<PlanReading?>? PlansAsRead { get; init; }

    /// <summary>
    /// Runs work on the plan files away from the window's thread, naming it on screen, then what it returns on that
    /// thread; unset, it runs in place.
    /// </summary>
    public Func<string, Func<Action>, Task> OffThread { get; init; } = (_, work) =>
    {
        work()();

        return Task.CompletedTask;
    };

    /// <summary>Told what to say when making the workstream fails, and the failure itself.</summary>
    public Action<string, Exception>? Refused { get; init; }

    /// <summary>The project the composer is being opened from, which its card joins.</summary>
    public Func<string?>? OpensInto { get; init; }

    /// <summary>Whether a card is being made, so what was typed is kept until it is known to be saved.</summary>
    public bool IsMaking
    {
        get => _isMaking;
        private set
        {
            if (Set(ref _isMaking, value))
            {
                CanOpenChanged();
            }
        }
    }

    /// <summary>Told when whether the composer can be opened may have changed, for the commands elsewhere that open it.</summary>
    public Action CanOpenChanged { get; init; } = () => { };

    /// <summary>Why the composer cannot be opened now, or null when it can.</summary>
    public string? WhyItCannotOpen => IsOpen ? "New workstream is open" : IsMaking ? "The last new workstream is still being made" : null;

    /// <summary>Why the last press of Create made nothing; empty when it did not fail.</summary>
    public string WhyNotMade
    {
        get => _whyNotMade;
        private set => Set(ref _whyNotMade, value);
    }

    /// <summary>Whether the composer is showing.</summary>
    public bool IsOpen
    {
        get => _isOpen;
        set
        {
            if (Set(ref _isOpen, value))
            {
                CanOpenChanged();
            }
        }
    }

    /// <summary>The card heading and the tab title.</summary>
    public string Title
    {
        get => _title;
        set
        {
            if (Set(ref _title, value))
            {
                Raise(nameof(Key));
                Raise(nameof(ReportPath));
                Raise(nameof(CanCreate));
            }
        }
    }

    /// <summary>The key this title will produce, shown so the plan file is never a surprise.</summary>
    public string Key => WorkstreamKey.Unique(_title, _taken);

    /// <summary>Whether this is a follow-on spawned from another card.</summary>
    public bool IsFollowOn => _parent is not null;

    /// <summary>The card this follow-on is spawned from, as the dialog names it.</summary>
    public string ParentTitle => _parent?.Title ?? string.Empty;

    /// <summary>Whether the parent waits on a report from the follow-on.</summary>
    public bool ReportBack
    {
        get => _reportBack;
        set => Set(ref _reportBack, value);
    }

    /// <summary>Where the follow-on writes its report: under its parent's working directory.</summary>
    public string ReportPath => _parent is null
        ? string.Empty
        : BriefFolder.ReportPath(_parent.WorkingDirectory, _briefFolderName(), Key);

    /// <summary>
    /// Shows the composer for a follow-on to <paramref name="parent"/>: same working directory, so it
    /// keeps the same memory, and the same row. Creating it records that the parent hands over to it.
    /// </summary>
    public void OpenFollowOn(Workstream parent)
    {
        ArgumentNullException.ThrowIfNull(parent);

        Open();
        _parent = parent;
        ReportBack = false;
        WorkingDirectory = parent.WorkingDirectory;

        if (parent.Area is { } area && Areas.Contains(area))
        {
            Area = area;
        }

        Raise(nameof(IsFollowOn));
        Raise(nameof(ParentTitle));
        Raise(nameof(ReportPath));
    }

    /// <summary>Where the session will start.</summary>
    public string WorkingDirectory
    {
        get => _workingDirectory;
        set
        {
            if (Set(ref _workingDirectory, value))
            {
                Raise(nameof(WorkingDirectoryExists));
                Raise(nameof(CanCreate));
            }
        }
    }

    /// <summary>Whether the working directory is there.</summary>
    public bool WorkingDirectoryExists => Directory.Exists(_workingDirectory);

    /// <summary>The prompt the session opens with.</summary>
    public string Prompt
    {
        get => _prompt;
        set
        {
            if (Set(ref _prompt, value))
            {
                Raise(nameof(CanCreate));
            }
        }
    }

    /// <summary>The colour the allocator chose, shown before it becomes permanent.</summary>
    public string ColourHex
    {
        get => _colourHex;
        set => Set(ref _colourHex, value);
    }

    /// <summary>The board's columns, to choose between.</summary>
    public ObservableCollection<string> Stages { get; } = [];

    /// <summary>The board's rows, to choose between.</summary>
    public ObservableCollection<string> Areas { get; } = [];

    /// <summary>
    /// Which column the card goes in. Until 2026-09-23 there was no choice and every new workstream
    /// landed in the first cell, wherever the person making it meant it to go.
    /// </summary>
    public string Stage
    {
        get => _stage;
        set => Set(ref _stage, value);
    }

    /// <summary>Which row the card goes in.</summary>
    public string Area
    {
        get => _area;
        set => Set(ref _area, value);
    }

    /// <summary>Whether the board has rows worth choosing between. One row is not a choice.</summary>
    public bool HasAreas => Areas.Count > 1;

    /// <summary>Whether to open a tab as soon as the workstream exists.</summary>
    public bool StartNow
    {
        get => _startNow;
        set => Set(ref _startNow, value);
    }

    /// <summary>Whether there is enough here to write a plan a launch can use.</summary>
    public bool CanCreate =>
        !string.IsNullOrWhiteSpace(_title)
        && !string.IsNullOrWhiteSpace(_prompt)
        && WorkingDirectoryExists;

    /// <summary>
    /// Makes the card for an approved proposal without showing the composer: the plan and the follow-on Create would make,
    /// titled, prompted and reporting as the proposal says, in the first column and the proposer's row. What is being typed in
    /// an open composer is left alone.
    /// </summary>
    /// <returns>
    /// The writing, to run in the background; it gives back what puts the card on the board, on the window's thread, and says the
    /// card's key or why it could not be made.
    /// </returns>
    public Func<Func<ProposalApproval>> FromProposal(Workstream parent, WorkstreamProposal proposal, bool startNow, bool bySession = false, ProposedMembers? members = null)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(proposal);

        IReadOnlyList<string> alsoTaken = [.. _takenKeys()];
        IReadOnlyList<string> areas = _areas();
        string stage = _stages().FirstOrDefault() ?? string.Empty;
        string area = parent.Area is { } own && areas.Contains(own) ? own : areas.FirstOrDefault() ?? string.Empty;
        string briefFolder = _briefFolderName();
        string? project = members?.ProjectOf(proposal);
        string colour = _colours.Allocate(new ColourAllocationState(ColoursInUse(), []));

        return () =>
        {
            if (!Directory.Exists(parent.WorkingDirectory))
            {
                return Refusing($"{parent.WorkingDirectory}, {parent.Title}'s working directory, is not there, so the card cannot be made.");
            }

            string key = WorkstreamKey.Unique(proposal.Request.Title, [.. _plans.Keys(), .. alsoTaken]);

            if (members?.Place(project, proposal, key) is { } notPlaced)
            {
                return Refusing(notPlaced);
            }

            SessionPlan plan = new SessionPlan(_plans.NextOrder(), proposal.Request.Title.Trim(), colour, parent.WorkingDirectory, [], null,
                DateTimeOffset.Now.ToString("s"), ProposalPrompt.For(proposal.Request));

            if (!Added(key, plan, members))
            {
                return Refusing($"Another card took the name {key} at the same moment. Try again.");
            }

            string? reportTo = proposal.Request.ReportBack
                ? proposal.Request.ExpectedOutput ?? BriefFolder.ReportPath(parent.WorkingDirectory, briefFolder, key)
                : null;

            return () =>
            {
                _created(new NewWorkstream(key, stage, area, startNow, parent.Key, reportTo, proposal.Id, bySession));

                return ProposalApproval.Made(key);
            };
        };
    }

    private static Func<ProposalApproval> Refusing(string why) => () => ProposalApproval.Refused(why);

    // The row written for the card is taken out again when its plan is not.
    private bool Added(string key, SessionPlan plan, ProposedMembers? members)
    {
        bool isAdded = false;

        try
        {
            isAdded = _plans.TryAdd(key, plan);
        }
        finally
        {
            if (!isAdded)
            {
                members?.TakeBack(key);
            }
        }

        return isAdded;
    }

    private void Open()
    {
        _parent = null;
        _intoProject = OpensInto?.Invoke();
        WhyNotMade = string.Empty;
        IReadOnlyDictionary<string, SessionPlan> plans = PlansNow();
        _taken = [.. plans.Keys, .. _takenKeys()];
        Raise(nameof(CanCreate));
        Raise(nameof(IsFollowOn));
        Raise(nameof(ParentTitle));
        Title = string.Empty;
        Prompt = string.Empty;
        WorkingDirectory = SuggestedWorkingDirectory(plans.Values);
        StartNow = true;
        ColourHex = _colours.Allocate(new ColourAllocationState(ColoursInUse(), []));

        Fill(Stages, _stages());
        Fill(Areas, _areas());
        Stage = Stages.FirstOrDefault() ?? string.Empty;
        Area = Areas.FirstOrDefault() ?? string.Empty;
        Raise(nameof(HasAreas));

        IsOpen = true;
    }

    private static void Fill(ObservableCollection<string> collection, IReadOnlyList<string> values)
    {
        collection.Clear();

        foreach (string value in values)
        {
            collection.Add(value);
        }
    }

    private IReadOnlyDictionary<string, SessionPlan> PlansNow() => PlansAsRead is { } asRead
        ? asRead()?.Plans ?? new Dictionary<string, SessionPlan>()
        : _plans.Keys().Select(key => (Key: key, Plan: _plans.TryRead(key))).Where(each => each.Plan is not null)
            .ToDictionary(each => each.Key, each => each.Plan!, StringComparer.OrdinalIgnoreCase);

    private static string SuggestedWorkingDirectory(IEnumerable<SessionPlan> plans)
    {
        IGrouping<string, string>? existing = plans
            .Select(plan => plan.Cwd)
            .Where(cwd => !string.IsNullOrWhiteSpace(cwd))
            .GroupBy(cwd => cwd, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

        return existing?.Key ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    private async Task CreateAsync()
    {
        string title = Title;
        Workstream? parent = _parent;
        string? reportFolder = parent is not null && ReportBack ? _briefFolderName() : null;
        IReadOnlyCollection<string> alsoTaken = _takenKeys();
        SessionPlan plan = new SessionPlan(0, title.Trim(), ColourHex, WorkingDirectory.Trim(), [], null,
            DateTimeOffset.Now.ToString("s"), Prompt.Trim());
        NewWorkstream unnamed = new(string.Empty, Stage, Area, StartNow, parent?.Key, IntoProject: _intoProject);

        Action Write()
        {
            string key = _plans.AddNew(plan with { Order = _plans.NextOrder() }, alsoTaken);
            NewWorkstream made = unnamed with
            {
                Key = key,
                ReportTo = reportFolder is null ? null : BriefFolder.ReportPath(parent!.WorkingDirectory, reportFolder, key),
            };

            return () => SetUp(made, title);
        }

        IsMaking = true;
        IsOpen = false;

        try
        {
            await OffThread($"Making {title.Trim()}…", Write);
        }
        finally
        {
            IsMaking = false;
        }
    }

    private void SetUp(NewWorkstream made, string title)
    {
        try
        {
            _created(made);
        }
        catch (Exception failure)
        {
            Refused?.Invoke($"{title.Trim()} was made, but setting it up failed: {failure.Message}", failure);
        }
    }

    private void CouldNotCreate(Exception failure)
    {
        WhyNotMade = $"{Title.Trim()} was not made: {failure.Message}";
        Refused?.Invoke(WhyNotMade, failure);
        IsOpen = true;
    }

    private IReadOnlyList<string> ColoursInUse() =>
        [.. PlansNow().Values.Select(plan => plan.Color).Where(colour => !string.IsNullOrWhiteSpace(colour))];
}
