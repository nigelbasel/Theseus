using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using Theseus.Model.Abstractions;
using Theseus.Model.Domain;
using Theseus.Model.Launching;
using Theseus.Model.Sessions;
using Theseus.Model.Stopping;
using Theseus.ViewModels.Ports;

namespace Theseus.App.ViewModels;

/// <summary>
/// The editor for one workstream. It is the plan file's editor as much as the card's: everything it
/// writes goes back to <c>sessions\&lt;key&gt;.json</c>, which the Claude Code sessions also write,
/// so edits made here and edits made by a session are the same kind of change.
///
/// It is a slim panel in tabs. What is going on with the card - its title, Blocked,
/// Reopen tomorrow, Jira issues and links - applies the moment it changes, so the panel has no Save.
/// How its sessions start is edited in a dialog of its own, with Save and Cancel side by side. One
/// Save for everything, which also closed the drawer, once lost a half-made link without a word.
/// </summary>
public sealed class DetailDrawerViewModel : ObservableObject
{
    private readonly ISessionPlanFiles _plans;
    private readonly IRunLog _runs;
    private readonly IWorkflowRunReader _workflows;
    private readonly Action<WorkstreamCardViewModel> _saved;
    private readonly Action<WorkstreamCardViewModel, bool>? _archived;
    private readonly Action<WorkstreamCardViewModel>? _removed;
    private bool _isConfirmingDelete;

    private WorkstreamCardViewModel? _card;
    private string _title = string.Empty;
    private string _workingDirectory = string.Empty;
    private string _prompt = string.Empty;
    private string _everyStartPrompt = string.Empty;
    private string _newDirectory = string.Empty;
    private string _statusDocumentPath = string.Empty;
    private string _newJiraKey = string.Empty;
    private string _windowGroup = string.Empty;
    private int _boardOrder;
    private bool _isBlocked;
    private bool _isPaused;
    private bool _reopenTomorrow;
    private bool _isOpen;
    private bool _loading;
    private DrawerTab _selectedTab;
    private bool _isEditingSetup;

    /// <summary>Creates the drawer over the stores it reads and writes.</summary>
    /// <param name="archived">Puts the workstream away, or brings it back.</param>
    /// <param name="removed">Destroys the workstream.</param>
    public DetailDrawerViewModel(ISessionPlanFiles plans, IRunLog runs, IWorkflowRunReader workflows,
        Action<WorkstreamCardViewModel> saved,
        Action<WorkstreamCardViewModel, bool>? archived = null,
        Action<WorkstreamCardViewModel>? removed = null)
    {
        _plans = plans;
        _runs = runs;
        _workflows = workflows;
        _saved = saved;
        _archived = archived;
        _removed = removed;

        ArchiveCommand = new Command(_ => Archive(), _ => _card is not null && !IsLive, this);
        DeleteCommand = new Command(_ => IsConfirmingDelete = true, _ => _card is not null && !IsLive, this);
        CancelDeleteCommand = new Command(_ => IsConfirmingDelete = false);
        ConfirmDeleteCommand = new Command(_ => Delete(), _ => _card is not null && !IsLive, this);

        CloseCommand = new Command(_ => IsOpen = false);
        EditSetupCommand = new Command(_ => IsEditingSetup = true, _ => _card is not null, this);
        SaveCommand = new Command(_ =>
        {
            Task saving = SaveSetup();
            IsEditingSetup = false;

            return saving;
        }, _ => _card is not null && IsSetupDirty, this);
        CancelSetupCommand = new Command(_ =>
        {
            if (_card is not null)
            {
                LoadSetup(_card.Workstream);
            }

            IsEditingSetup = false;
        });
        ShowLinksCommand = new Command(_ => SelectedTab = DrawerTab.Links);
        AddDirectoryCommand = new Command(_ => AddDirectory(), _ => CanAddDirectory, this);
        RemoveDirectoryCommand = new Command(RemoveDirectory, parameter => parameter is string, this);
        OpenWorkingDirectoryCommand = new Command(_ => Reveal(WorkingDirectory), _ => Directory.Exists(WorkingDirectory), this);
        OpenStatusDocumentCommand = new Command(_ => Reveal(HandoffDestination), _ => File.Exists(HandoffDestination), this);
        AddJiraKeyCommand = new Command(_ => AddJiraKey(), _ => CanAddJiraKey, this);
        RemoveJiraKeyCommand = new Command(RemoveJiraKey, parameter => parameter is string, this);
        RescanPromptCommand = new Command(_ => RescanPrompt(), _ => UnclaimedKeys.Count > 0, this);
        TagEditor = new TagEditorViewModel(() => [.. (TagsInUse?.Invoke() ?? []).Select(use => use.Tag)], ApplyOverview);
    }

    /// <summary>Opens the card's working folder and handover file.</summary>
    public required IDesktop Desktop { get; init; }

    /// <summary>The board the card is on, which shows what is being saved of it.</summary>
    public required BoardViewModel Board { get; init; }

    /// <summary>The card's Tags field (card-search-and-tags item 10); a change applies at once, as the rest of the panel does.</summary>
    public TagEditorViewModel TagEditor { get; }

    /// <summary>The tags in use on the board, offered as a tag is typed. Set by the shell.</summary>
    public Func<IReadOnlyList<Theseus.Model.Board.TagCount>>? TagsInUse { get; set; }

    /// <summary>Puts this workstream away, or brings it back when it is already away.</summary>
    public Command ArchiveCommand { get; }

    /// <summary>Asks whether this workstream should really be destroyed.</summary>
    public Command DeleteCommand { get; }

    /// <summary>Destroys it.</summary>
    public Command ConfirmDeleteCommand { get; }

    /// <summary>Thinks better of it.</summary>
    public Command CancelDeleteCommand { get; }

    /// <summary>Whether the delete confirmation is showing.</summary>
    public bool IsConfirmingDelete
    {
        get => _isConfirmingDelete;
        private set => Set(ref _isConfirmingDelete, value);
    }

    /// <summary>
    /// The terminal window this workstream's sessions start in, when the lane is not the right
    /// answer. Blank means the lane decides.
    /// </summary>
    public string WindowGroup
    {
        get => _windowGroup;
        set => SetSetup(ref _windowGroup, value);
    }

    /// <summary>The tab showing.</summary>
    public DrawerTab SelectedTab
    {
        get => _selectedTab;
        set
        {
            if (Set(ref _selectedTab, value))
            {
                Raise(nameof(SelectedTabIndex));
            }
        }
    }

    /// <summary>The tab showing, as the tab control counts them.</summary>
    public int SelectedTabIndex
    {
        get => (int)_selectedTab;
        set => SelectedTab = (DrawerTab)value;
    }

    /// <summary>Whether the setup dialog holds edits that have not been saved.</summary>
    public bool IsSetupDirty =>
        _card is { Workstream: var saved }
        && (!string.Equals(_workingDirectory, saved.WorkingDirectory, StringComparison.Ordinal)
            || !AddDirectories.SequenceEqual(saved.AddDirectories, StringComparer.Ordinal)
            || !string.Equals(_prompt, saved.Prompt, StringComparison.Ordinal)
            || Blank(_everyStartPrompt) != saved.EveryStartPrompt
            || Blank(_statusDocumentPath) != saved.StatusDocumentPath
            || Blank(_windowGroup) != saved.WindowGroup
            || _boardOrder != saved.BoardOrder);

    /// <summary>Whether the setup dialog is open.</summary>
    public bool IsEditingSetup
    {
        get => _isEditingSetup;
        private set => Set(ref _isEditingSetup, value);
    }

    /// <summary>Opens the setup dialog.</summary>
    public Command EditSetupCommand { get; }

    /// <summary>Closes the setup dialog, putting back what was there.</summary>
    public Command CancelSetupCommand { get; }

    /// <summary>Shows the Links tab, from the chain line on Overview.</summary>
    public Command ShowLinksCommand { get; }

    /// <summary>Whether this workstream is put away.</summary>
    public bool IsArchived => _card?.Workstream.IsArchived ?? false;

    /// <summary>Whether a session is running, which is what stops either from being possible.</summary>
    public bool IsLive => _card?.IsLive ?? false;

    /// <summary>Beside the More button, why Archive is greyed, so it is not found only inside the menu.</summary>
    public string ArchiveWhyNot => IsLive ? "Stop its session first" : string.Empty;

    /// <summary>What deleting will destroy, said before it is done.</summary>
    public string DeleteConsequence => WorkstreamRemoval.Consequence(Key);

    /// <summary>Hides the drawer.</summary>
    public Command CloseCommand { get; }

    /// <summary>The card the drawer is showing, for the commands that act on it from the board.</summary>
    public WorkstreamCardViewModel? Card => _card;

    /// <summary>Writes the setup back to the plan and board files and closes the setup dialog.</summary>
    public Command SaveCommand { get; }

    /// <summary>Adds the typed directory to the session's scope.</summary>
    public Command AddDirectoryCommand { get; }

    /// <summary>Removes one directory from the session's scope.</summary>
    public Command RemoveDirectoryCommand { get; }

    /// <summary>Opens the working directory in Explorer.</summary>
    public Command OpenWorkingDirectoryCommand { get; }

    /// <summary>Opens the handover document.</summary>
    public Command OpenStatusDocumentCommand { get; }

    /// <summary>Adds the typed Jira key to the workstream.</summary>
    public Command AddJiraKeyCommand { get; }

    /// <summary>Removes one Jira key from the workstream.</summary>
    public Command RemoveJiraKeyCommand { get; }

    /// <summary>Adds every key the prompt mentions that the workstream does not already have.</summary>
    public Command RescanPromptCommand { get; }

    /// <summary>The extra directories added to each session's scope.</summary>
    public ObservableCollection<string> AddDirectories { get; } = [];

    /// <summary>This workstream's past launches, newest first.</summary>
    public ObservableCollection<RunHistoryEntryViewModel> Runs { get; } = [];

    /// <summary>
    /// What was done to it that is not a run, such as a project's session pausing it (1.1e AC 16), newest first, each as
    /// "time  what".
    /// </summary>
    public ObservableCollection<string> Events { get; } = [];

    /// <summary>A card's events, set by the shell; null shows none.</summary>
    public Func<string, IReadOnlyList<Theseus.Model.Domain.CardEvent>>? EventsOf { get; set; }

    /// <summary>Reads in the background, showing what is read, then does what it gives back on the window's thread. Unset, all of it is done in place.</summary>
    public Func<string, Func<Action>, Task> OffThread { get; set; } = (_, read) =>
    {
        read()();

        return Task.CompletedTask;
    };

    /// <summary>The workflows this workstream's last session ran, newest first.</summary>
    public ObservableCollection<WorkflowRunViewModel> Workflows { get; } = [];

    /// <summary>Whether the drawer is showing.</summary>
    public bool IsOpen
    {
        get => _isOpen;
        set => Set(ref _isOpen, value);
    }

    /// <summary>The workstream's key, shown so the plan file it edits is never in doubt.</summary>
    public string Key => _card?.Key ?? string.Empty;

    /// <summary>Where the edits are written.</summary>
    public string PlanPath => _card is null ? string.Empty : _plans.PathFor(_card.Key);

    /// <summary>The workstream's colour, which is permanent and applies from the next launch.</summary>
    public string ColorHex => _card?.ColorHex ?? "#000000";

    /// <summary>
    /// Every Jira issue this workstream touches. Read from the prompt to begin with, and editable
    /// afterwards: prompts name requirement numbers and build identifiers that read like keys, and
    /// issues move between projects long after the prompt that named them was written.
    /// </summary>
    public ObservableCollection<string> JiraKeys { get; } = [];

    /// <summary>A key being typed, before it is added.</summary>
    public string NewJiraKey
    {
        get => _newJiraKey;
        set
        {
            if (Set(ref _newJiraKey, value))
            {
                Raise(nameof(CanAddJiraKey));
            }
        }
    }

    /// <summary>Whether what has been typed is a key this workstream does not already have.</summary>
    public bool CanAddJiraKey =>
        JiraKeyExtractor.Normalise(_newJiraKey) is { } key && !JiraKeys.Contains(key, StringComparer.Ordinal);

    /// <summary>The keys the prompt mentions that the workstream is not already carrying.</summary>
    public IReadOnlyList<string> UnclaimedKeys =>
        [.. JiraKeyExtractor.Extract(Prompt).Where(key => !JiraKeys.Contains(key, StringComparer.Ordinal))];

    /// <summary>
    /// The handover document, when the usual one is not the right one. Empty means Theseus looks for
    /// the notes the sessions have been keeping, which is right often enough that this is an override
    /// rather than something to fill in.
    /// </summary>
    public string StatusDocumentPath
    {
        get => _statusDocumentPath;
        set
        {
            if (SetSetup(ref _statusDocumentPath, value))
            {
                Raise(nameof(HandoffDestination));
            }
        }
    }

    /// <summary>The file a stop request will actually name, whether chosen or found.</summary>
    public string HandoffDestination => _card is null
        ? string.Empty
        : HandoffPath.For(_card.Workstream with { StatusDocumentPath = Blank(_statusDocumentPath) });

    /// <summary>The tab title and card heading. Saved as soon as it changes.</summary>
    public string Title
    {
        get => _title;
        set
        {
            if (Set(ref _title, value))
            {
                ApplyOverview();
            }
        }
    }

    /// <summary>Where sessions start.</summary>
    public string WorkingDirectory
    {
        get => _workingDirectory;
        set
        {
            if (SetSetup(ref _workingDirectory, value))
            {
                Raise(nameof(WorkingDirectoryExists));
            }
        }
    }

    /// <summary>Whether the working directory is still there.</summary>
    public bool WorkingDirectoryExists => Directory.Exists(_workingDirectory);

    /// <summary>The opening prompt.</summary>
    public string Prompt
    {
        get => _prompt;
        set
        {
            if (SetSetup(ref _prompt, value))
            {
                Raise(nameof(UnclaimedKeys));
            }
        }
    }

    /// <summary>What this workstream's sessions are told on every start, after the board's own prompts.</summary>
    public string EveryStartPrompt
    {
        get => _everyStartPrompt;
        set => SetSetup(ref _everyStartPrompt, value);
    }

    /// <summary>
    /// Whether the workstream has run before, which is when its opening prompt stops being sent. Judged
    /// the way a launch judges it, so the box is locked exactly when the prompt in it would be ignored.
    /// </summary>
    public bool HasRun =>
        _card is not null && SessionOpening.HasHistory(_card.Workstream, File.Exists(HandoffDestination));

    /// <summary>What the opening prompt is for, now.</summary>
    public string FirstRunHint => HasRun
        ? "Sent when this workstream first started, and never again. Kept here to read; to tell its sessions something from now on, use Every start."
        : "Sent once, on this workstream's first start. After that it is replaced by the continuation in Settings.";

    /// <summary>A directory being typed, before it is added.</summary>
    public string NewDirectory
    {
        get => _newDirectory;
        set
        {
            if (Set(ref _newDirectory, value))
            {
                Raise(nameof(CanAddDirectory));
            }
        }
    }

    /// <summary>Whether the typed directory can be added.</summary>
    public bool CanAddDirectory =>
        !string.IsNullOrWhiteSpace(_newDirectory)
        && !AddDirectories.Contains(_newDirectory.Trim(), StringComparer.OrdinalIgnoreCase);

    /// <summary>Position within the lane, and the order the morning's tabs open in.</summary>
    public int BoardOrder
    {
        get => _boardOrder;
        set => SetSetup(ref _boardOrder, value);
    }

    /// <summary>Whether the work is blocked. A flag on the card, deliberately not a lane. Saved at once.</summary>
    public bool IsBlocked
    {
        get => _isBlocked;
        set
        {
            if (Set(ref _isBlocked, value))
            {
                ApplyOverview();
            }
        }
    }

    /// <summary>Whether the work is paused: set aside on purpose, keeping its stage. Saved at once.</summary>
    public bool IsPaused
    {
        get => _isPaused;
        set
        {
            if (Set(ref _isPaused, value))
            {
                ApplyOverview();
            }
        }
    }

    /// <summary>Whether a whole-board Start should include this workstream. Saved at once.</summary>
    public bool ReopenTomorrow
    {
        get => _reopenTomorrow;
        set
        {
            if (Set(ref _reopenTomorrow, value))
            {
                ApplyOverview();
            }
        }
    }

    /// <summary>
    /// Whether a card's project is running, and who starts it and when, by key: the box's answer (item 5), given to the
    /// drawer too. Set by the shell; null keeps the plain Start.
    /// </summary>
    public Func<string, ProjectRunStart?>? WhoStarts { get; set; }

    /// <summary>Who starts it and when, while its project is running and starting it is the project's; null otherwise.</summary>
    public string? StartedBy => _card is null ? null : WhoStarts?.Invoke(_card.Key)?.Line;

    /// <summary>Whether the who-starts line shows.</summary>
    public bool HasStartedBy => !string.IsNullOrEmpty(StartedBy);

    // A session can end with no board refresh (the launcher reports it), so the who-starts line follows the card itself too.
    private void OnCardChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WorkstreamCardViewModel.PrimaryAction) or nameof(WorkstreamCardViewModel.Lifecycle)
            or nameof(WorkstreamCardViewModel.IsLive))
        {
            RefreshStart();
        }
        else if (e.PropertyName is nameof(WorkstreamCardViewModel.Workstream))
        {
            Raise(nameof(IsSetupDirty));
        }
    }

    /// <summary>Works out the who-starts line again, as the board refreshes.</summary>
    public void RefreshStart()
    {
        Raise(nameof(StartedBy));
        Raise(nameof(HasStartedBy));
    }

    /// <summary>Shows a workstream, loading its plan and its run history, on the tab asked for.</summary>
    public void Show(WorkstreamCardViewModel card, DrawerTab tab = DrawerTab.Overview)
    {
        ArgumentNullException.ThrowIfNull(card);

        if (IsOpen && ReferenceEquals(_card, card))
        {
            SelectedTab = tab;

            return;
        }

        Load(card, tab);
    }

    /// <summary>
    /// Brings Blocked and Reopen tomorrow into line with the card after they were changed from its
    /// menu, without touching anything being edited.
    /// </summary>
    public void Reload(WorkstreamCardViewModel card)
    {
        if (!ReferenceEquals(_card, card))
        {
            return;
        }

        _loading = true;
        IsBlocked = card.Workstream.IsBlocked;
        IsPaused = card.Workstream.IsPaused;
        ReopenTomorrow = card.Workstream.ReopenTomorrow;
        TagEditor.MergeInto(card.Workstream.Tags);
        _loading = false;
    }

    private void Load(WorkstreamCardViewModel card, DrawerTab tab)
    {
        _loading = true;

        if (_card is not null)
        {
            _card.PropertyChanged -= OnCardChanged;
        }

        _card = card;
        _card.PropertyChanged += OnCardChanged;
        Raise(nameof(Card));
        RefreshStart();
        Workstream workstream = card.Workstream;

        Title = workstream.Title;
        IsBlocked = workstream.IsBlocked;
        IsPaused = workstream.IsPaused;
        ReopenTomorrow = workstream.ReopenTomorrow;
        LoadSetup(workstream);
        IsEditingSetup = false;

        JiraKeys.Clear();
        foreach (string key in workstream.JiraKeys)
        {
            JiraKeys.Add(key);
        }

        NewJiraKey = string.Empty;
        TagEditor.Load(workstream.Tags);
        IsConfirmingDelete = false;

        Raise(nameof(IsArchived));
        Raise(nameof(IsLive));
        Raise(nameof(ArchiveWhyNot));
        Raise(nameof(DeleteConsequence));

        Runs.Clear();
        Events.Clear();
        Workflows.Clear();
        HasNoRuns = false;
        _ = OffThread($"Reading what {workstream.Title} has done…", () => History(card, workstream.LastSessionId));

        Raise(nameof(Key));
        Raise(nameof(PlanPath));
        Raise(nameof(ColorHex));
        Raise(nameof(UnclaimedKeys));
        Raise(nameof(HandoffDestination));

        _loading = false;
        SelectedTab = tab;
        IsOpen = true;
    }

    /// <summary>Whether the card has no runs, as read: not while they are still being read.</summary>
    public bool HasNoRuns
    {
        get;
        private set => Set(ref field, value);
    }

    private Action History(WorkstreamCardViewModel card, string? session)
    {
        string key = card.Key;
        RunHistoryEntryViewModel[] runs = [.. _runs.Read()
            .Where(run => string.Equals(run.WorkstreamKey, key, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(run => run.StartedUtc)
            .Select(run => new RunHistoryEntryViewModel(run))];
        string[] events = [.. (EventsOf?.Invoke(key) ?? []).OrderByDescending(each => each.AtUtc)
            .Select(each => $"{each.AtUtc.ToLocalTime():ddd d MMM HH:mm}  {each.Text}")];
        WorkflowRunViewModel[] workflows = [.. _workflows.Read(session).Select(workflow => new WorkflowRunViewModel(workflow))];

        return () =>
        {
            // Another card may have been opened while this one's was read.
            if (_card != card)
            {
                return;
            }

            Fill(Runs, runs);
            HasNoRuns = runs.Length == 0;
            Fill(Events, events);
            Fill(Workflows, workflows);
        };
    }

    private static void Fill<T>(ObservableCollection<T> shown, IEnumerable<T> read)
    {
        shown.Clear();

        foreach (T each in read)
        {
            shown.Add(each);
        }
    }

    private void LoadSetup(Workstream workstream)
    {
        WorkingDirectory = workstream.WorkingDirectory;
        Prompt = workstream.Prompt;
        EveryStartPrompt = workstream.EveryStartPrompt ?? string.Empty;
        Raise(nameof(HasRun));
        Raise(nameof(FirstRunHint));
        StatusDocumentPath = workstream.StatusDocumentPath ?? string.Empty;
        WindowGroup = workstream.WindowGroup ?? string.Empty;
        BoardOrder = workstream.BoardOrder;
        NewDirectory = string.Empty;

        AddDirectories.Clear();
        foreach (string directory in workstream.AddDirectories)
        {
            AddDirectories.Add(directory);
        }

        Raise(nameof(IsSetupDirty));
    }

    private void AddJiraKey()
    {
        JiraKeys.Add(JiraKeyExtractor.Normalise(NewJiraKey)!);
        NewJiraKey = string.Empty;
        Raise(nameof(UnclaimedKeys));
        ApplyOverview();
    }

    private void RemoveJiraKey(object? parameter)
    {
        if (parameter is string key)
        {
            JiraKeys.Remove(key);
            Raise(nameof(CanAddJiraKey));
            Raise(nameof(UnclaimedKeys));
            ApplyOverview();
        }
    }

    private void RescanPrompt()
    {
        foreach (string key in UnclaimedKeys)
        {
            JiraKeys.Add(key);
        }

        Raise(nameof(UnclaimedKeys));
        ApplyOverview();
    }

    private void AddDirectory()
    {
        AddDirectories.Add(NewDirectory.Trim());
        NewDirectory = string.Empty;
        Raise(nameof(IsSetupDirty));
    }

    private void RemoveDirectory(object? parameter)
    {
        if (parameter is string directory)
        {
            AddDirectories.Remove(directory);
            Raise(nameof(CanAddDirectory));
            Raise(nameof(IsSetupDirty));
        }
    }

    private void ApplyOverview()
    {
        if (_loading || _card is null)
        {
            return;
        }

        Workstream before = _card.Workstream;
        Workstream held = IsPaused ? _card.Workstream.Pause() : _card.Workstream.Resume();

        _card.Workstream = held with
        {
            Title = Title,
            IsBlocked = IsBlocked,
            ReopenTomorrow = ReopenTomorrow,
            JiraKeys = [.. JiraKeys],
            RemovedJiraKeys = JiraKeySelection.Removed(
                _card.Workstream.JiraKeys, JiraKeys, _card.Workstream.RemovedJiraKeys),
            Tags = TagEditor.MergeInto(_card.Workstream.Tags),
        };

        // Of all this, only the title is in the plan. It is being saved before the board is laid out from the plans as last read.
        if (!string.Equals(before.Title, Title, StringComparison.Ordinal))
        {
            Workstream after = before with { Title = Title };
            _ = Save(_card, new SetupEdit(before, after), new SessionPlan(BoardOrder, after.Title, after.ColorHex, after.WorkingDirectory,
                after.AddDirectories, after.LastSessionId, DateTimeOffset.Now.ToString("s"), after.Prompt));
        }

        _saved(_card);
    }

    private Task SaveSetup()
    {
        if (_card is null)
        {
            return Task.CompletedTask;
        }

        WorkstreamCardViewModel card = _card;
        SetupEdit edit = new(card.Workstream, card.Workstream with
        {
            WorkingDirectory = WorkingDirectory,
            AddDirectories = [.. AddDirectories],
            Prompt = Prompt,
            BoardOrder = BoardOrder,
            StatusDocumentPath = Blank(StatusDocumentPath),
            WindowGroup = Blank(WindowGroup),
            EveryStartPrompt = Blank(EveryStartPrompt),
        });
        SessionPlan unwritten = new SessionPlan(BoardOrder, Title, ColorHex, WorkingDirectory, [.. AddDirectories], card.Workstream.LastSessionId,
            DateTimeOffset.Now.ToString("s"), Prompt);

        card.Workstream = edit.After;
        Raise(nameof(IsSetupDirty));

        return Save(card, edit, unwritten);
    }

    private async Task Save(WorkstreamCardViewModel card, SetupEdit edit, SessionPlan unwritten)
    {
        string? whyNot = null;
        await Board.Saves.InTurn(card.Key, edit, () => Presses.Run($"save:{card.Key}", $"Saving {card.Title}…", () =>
        {
            WritePlan(card.Key, edit, unwritten);

            return () =>
            {
                Board.Change(card.Key, edit.On);
                Board.ShowWritten(card.Key);
            };
        }, why => whyNot = why));

        if (whyNot is not null)
        {
            NotSaved?.Invoke($"{card.Title} was not saved: {whyNot}");
            card.Workstream = Board.Saves.With(edit.Undone(card.Workstream));
            Board.Change(card.Key, now => Board.Saves.With(edit.Undone(now)));
            Board.ShowSaved();
            ShowTitleOf(card, edit);
            Raise(nameof(IsSetupDirty));
        }
    }

    // A title that could not be saved is taken back where it was typed too, unless it has been typed over since.
    private void ShowTitleOf(WorkstreamCardViewModel card, SetupEdit unsaved)
    {
        if (_card?.Key == card.Key && Title == unsaved.After.Title && Title != card.Workstream.Title)
        {
            _loading = true;
            Title = card.Workstream.Title;
            _loading = false;
        }
    }

    private void WritePlan(string key, SetupEdit edit, SessionPlan unwritten)
    {
        if (_plans.TryRead(key) is null)
        {
            _plans.Write(key, unwritten);
        }

        _plans.Update(key, plan => edit.On(plan) with { WrittenAt = DateTimeOffset.Now.ToString("s") });
    }

    private PressesOnce Presses => field ??= new PressesOnce((what, work) => OffThread(what, work), Log);

    /// <summary>Where a save that failed is logged.</summary>
    public BackgroundLog Log { get; init; } = new();

    /// <summary>Whether a card's session is starting or running.</summary>
    public Func<string, bool> IsUnderWay { get; init; } = _ => false;

    /// <summary>Told why what was typed could not be saved.</summary>
    public Action<string>? NotSaved { get; set; }

    private bool SetSetup<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (!Set(ref field, value, name))
        {
            return false;
        }

        Raise(nameof(IsSetupDirty));

        return true;
    }

    private void Archive()
    {
        if (_card is not { } card)
        {
            return;
        }

        bool archived = !IsArchived;

        _card = null;
        IsOpen = false;
        _archived?.Invoke(card, archived);
    }

    private Task Delete()
    {
        if (_card is not { } card)
        {
            return Task.CompletedTask;
        }

        IsConfirmingDelete = false;
        _card = null;
        IsOpen = false;

        if (Board.Saves.Ended(card.Key).IsCompleted)
        {
            RemoveUnlessStarted(card);

            return Task.CompletedTask;
        }

        return DeleteOnceSaved(card);
    }

    // A save writes the plan of a card that has none, so one still to run would bring a deleted card back.
    private async Task DeleteOnceSaved(WorkstreamCardViewModel card)
    {
        while (!Board.Saves.Ended(card.Key).IsCompleted)
        {
            await Board.Saves.Ended(card.Key);
        }

        await Presses.Run($"delete:{card.Key}", $"Deleting {card.Title}…", () => () => RemoveUnlessStarted(card),
            why => NotSaved?.Invoke($"{card.Title} was not deleted: {why}"));
    }

    private void RemoveUnlessStarted(WorkstreamCardViewModel card)
    {
        if (card.IsLive || IsUnderWay(card.Key))
        {
            NotSaved?.Invoke($"{card.Title} was not deleted: its session is starting, running or queued.");

            return;
        }

        _removed?.Invoke(card);
    }

    private static string? Blank(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void Reveal(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        Desktop.Open(path);
    }
}
