using Theseus.Model.Domain;
using System.IO;
using Theseus.App.Services;
using Theseus.Model.Abstractions;
using Theseus.Model.Links;
using Theseus.Model.Method;
using Theseus.Model.Setup;
using Theseus.Model.Persistence;
using Theseus.Model.Projects;
using Theseus.Model.Questions;
using Theseus.Model.Sessions;
using Theseus.Model.Stopping;
using Theseus.Model.Waits;
using Theseus.ViewModels.Ports;

namespace Theseus.App.ViewModels;

/// <summary>
/// The stores the shell reads and writes, made over the folders given and reporting to the board's store notice, so the
/// shell is handed them and opens none itself. Each wave-2 feature takes its own stores from here as it moves them.
/// </summary>
public sealed class ShellStores
{
    private readonly ShellFolders _folders;
    private readonly StoreHealth _health;
    private readonly GuardedFile _holdoutList;

    /// <summary>Opens every store under <paramref name="folders"/>, each data file claimed from <paramref name="files"/>.</summary>
    public ShellStores(ShellFolders folders, DataFiles files, IClock clock, StoreHealth health, IProjectReadings projects,
        IProjectFolderEvents projectFolder, MethodInUse method, IToolRunner tools)
    {
        _folders = folders;
        _health = health;
        _holdoutList = new GuardedFile(folders.HoldoutList, "the holdout folders", StoreFailureMode.ReadOnly);
        Method = method;
        Tools = tools;
        Projects = projects;
        ProjectFolder = projectFolder;
        CardEvents = new CardEventLog(files.Claim("card-events.jsonl"));
        OwnerEvents = new OwnerEventLog(files.Claim("owner-events.jsonl"));
        StartRequests = new StartRequestBook(new StartRequestStore(files.Claim("start-requests.json"), health), clock);
        StopRequests = new StopRequestStore(folders.StopRequests);
        Tells = new StopRequestStore(folders.Tells);
        HookInbox inbox = new(folders.OwnerQuestions);
        Questions = new OwnerQuestionStore(folders.OwnerQuestions, inbox);
        Prompts = new PermissionPromptStore(folders.PermissionPrompts, inbox);
        ReportsOpened = new ReportsOpened(files.Claim("reports-opened.json"), health);
        RememberedProjects = new RememberedProjects(files.Claim("project-members.json"), health);
        Acceptances = new SpecAcceptanceStore(files.Claim("spec-acceptances.json"), health)
        {
            Texts = new AcceptedSpecTexts(files.Claim("accepted-spec-texts.json"), health),
        };
        Reported = new ReportedAcceptanceStore(files.Claim("reported-acceptances.json"), health);
        DoneBeforeLessons = new DoneBeforeLessons(files.Claim("done-before-lessons.json"), health);
        files.Defer(DoneBeforeLessons.Document);
        PieceIds = new PieceIdBook(files.Claim("piece-ids.json"), health: health);
        LeftPaused = new LeftPaused(files.Claim("left-paused.json"), health);
        CarriedAnswers = new CarriedAnswerStore(files.Claim("carried-answers.json"), health);
        files.Defer(CardEvents.Saves);
        files.Defer(OwnerEvents.Saves);
        files.Defer(ReportsOpened.Saves);
        files.Defer(Acceptances.Saves);
        files.Defer(Acceptances.Texts.Saves);
        files.Defer(Reported.Saves);
        files.Defer(LeftPaused.Saves);
        files.Defer(CarriedAnswers.Saves);
        WorkflowActivity = new WorkflowActivityReader(folders.ClaudeProjects);
        WorkflowRuns = new WorkflowRunReader(folders.ClaudeProjects);

        if (folders.DamagedHoldoutLists.Count > 0)
        {
            HoldoutListWasDamaged();
        }
    }

    /// <summary>The method files Theseus applies: the method in use, else the copy built in.</summary>
    public MethodInUse Method { get; }

    /// <summary>Runs the tools the method needs, for the setup's tools check.</summary>
    public IToolRunner Tools { get; }

    /// <summary>Opens files, folders and addresses, and copies text.</summary>
    public IDesktop Desktop { get; internal set; } = new WindowsDesktop();

    /// <summary>Looks at the terminal windows open on the desktop, and their tabs.</summary>
    public Func<IReadOnlyList<TerminalWindow>> Terminals { get; internal set; } = () => TerminalWindows.All();

    /// <summary>Brings the terminal of a process to the front, on the tab of a title.</summary>
    public Func<int, string?, FocusOutcome> Focus { get; internal set; } = TerminalFocus.FocusSession;

    /// <summary>Types a line into the terminal tab of a process, by its title, when its console cannot be joined.</summary>
    public Func<int, string?, string, bool, NudgeOutcome> TypeInTab { get; internal set; } =
        (processId, tab, line, cutIn) => TabNudge.Nudge(processId, tab, line, cutIn);

    /// <summary>The projects in the projects folder.</summary>
    public IProjectReadings Projects { get; }

    /// <summary>Says which projects' files changed.</summary>
    public IProjectFolderEvents ProjectFolder { get; }

    /// <summary>What happened to each card, as its details show.</summary>
    public CardEventLog CardEvents { get; }

    /// <summary>What the owner did that a session is told of.</summary>
    public OwnerEventLog OwnerEvents { get; }

    /// <summary>Sessions' requests to start cards the owner paused.</summary>
    public StartRequestBook StartRequests { get; }

    /// <summary>Stop requests, shared with the hook.</summary>
    public IStopRequestStore StopRequests { get; internal set; }

    /// <summary>Text waiting for a session's next turn.</summary>
    public IStopRequestStore Tells { get; internal set; }

    /// <summary>The questions sessions have open for the owner.</summary>
    public OwnerQuestionStore Questions { get; }

    /// <summary>The prompts sessions are stopped at.</summary>
    public PermissionPromptStore Prompts { get; }

    /// <summary>Which reports the owner has opened.</summary>
    public ReportsOpened ReportsOpened { get; }

    /// <summary>Each project's members, remembered while its file does not read.</summary>
    public RememberedProjects RememberedProjects { get; }

    /// <summary>Specs the owner accepted.</summary>
    public SpecAcceptanceStore Acceptances { get; }

    /// <summary>Acceptances already reported to a session.</summary>
    public ReportedAcceptanceStore Reported { get; }

    /// <summary>The work done before lessons were asked for.</summary>
    public DoneBeforeLessons DoneBeforeLessons { get; }

    /// <summary>The ids given to project pieces.</summary>
    public PieceIdBook PieceIds { get; }

    /// <summary>Cards left paused, so a later look can tell.</summary>
    public LeftPaused LeftPaused { get; }

    /// <summary>What each card's last start carried to its session.</summary>
    public CarriedAnswerStore CarriedAnswers { get; }

    /// <summary>The workflow activity of each session.</summary>
    public IWorkflowActivityReader WorkflowActivity { get; internal set; }

    /// <summary>Each session's workflow runs.</summary>
    public IWorkflowRunReader WorkflowRuns { get; internal set; }

    /// <summary>When a session last wrote to its transcript, or null when it has none.</summary>
    public DateTimeOffset? LastWrote(string sessionId) =>
        TranscriptLocator.Find(sessionId, _folders.ClaudeProjects) is { } transcript ? File.GetLastWriteTimeUtc(transcript) : null;

    /// <summary>Reads what a press in the window would otherwise be the first to read.</summary>
    public void ReadAhead()
    {
        ReportsOpened.ReadAhead();
        Acceptances.Load();
        Acceptances.Texts?.ReadAhead();
        Reported.Load();
        LeftPaused.ReadAhead();
    }

    /// <summary>Has what a press in the window changes here saved in the background.</summary>
    public void SaveWith(SavesOffWindow saves)
    {
        ArgumentNullException.ThrowIfNull(saves);

        saves.Take(CardEvents.Saves, "Saving what happened to the cards…");
        saves.Take(OwnerEvents.Saves, "Saving what you did…");
        saves.Take(ReportsOpened.Saves, "Saving the reports you have opened…");
        saves.Take(Acceptances.Saves, "Saving the specs you accepted…");
        saves.Take(Reported.Saves, "Saving the specs waiting for you…");
        saves.Take(LeftPaused.Saves, "Saving the cards you left paused…");
        saves.Take(CarriedAnswers.Saves, "Saving the answers on their way…");

        if (Acceptances.Texts is { } texts)
        {
            saves.Take(texts.Saves, "Saving the accepted specs' text…");
        }
    }

    internal void HoldoutListWasDamaged() => _health.Report(new StoreProblem(_holdoutList, StoreProblemKind.EntriesLost,
        "The list of holdout folders was damaged, so Theseus made it again. A folder added by hand may be missing, and then the guard no longer protects it. "
        + $"Compare {_holdoutList.Path} with each damaged copy ({string.Join(", ", _folders.DamagedHoldoutLists)}), then delete the copies: this shows at each start until you do."));

    // Theseus records the ending beside the stop it asks for; the owner's or a lead's stop has no such record.
    // The events are kept in memory and the stops are not, so most cards are answered without a file being opened.
    internal bool TheseusAskedToStop(string cardKey, string sessionId)
    {
        List<DateTimeOffset> asked = [.. CardEvents.For(cardKey).Where(each => each.Kind == CardEventKind.AskedToEnd).Select(each => each.AtUtc)];

        return asked.Count > 0
               && (StopRequests.Waiting(sessionId) ?? StopRequests.Delivered(sessionId)) is { } stop
               && asked.Any(at => (at - stop.RequestedUtc).Duration() < TimeSpan.FromMinutes(1));
    }
}
