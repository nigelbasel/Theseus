using Theseus.Launcher;
using System.Collections.Concurrent;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Abstractions;
using Theseus.Model.Board;
using Theseus.Model.Domain;
using Theseus.Model.Launching;
using Theseus.Model.Messaging;
using Theseus.Model.Persistence;
using Theseus.Model.Running;
using Theseus.Model.Sessions;
using Theseus.Model.Settings;
using Theseus.Model.Stopping;
using Theseus.Model.Terminal;
using Theseus.Tests.Duties;
using Theseus.ViewModels.Ports;
using Theseus.Infrastructure.Persistence.Projects;
using Theseus.Tests.Projects;
using Theseus.Model.Projects;
using Theseus.Tests.Performance;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// The real shell and launch coordinator, built as the app builds them but over temporary folders and fakes: nothing
/// is read from or written to this machine's own data, Claude Code folders or terminals. The plan, board and run
/// stores are the real ones, wrapped to count every call, so a test can show a step touched none of them.
/// </summary>
internal sealed class ShellFixture : IDisposable
{
    /// <summary>A process id no Windows process can have, so nothing can ever be typed into a real console.</summary>
    public const int NoSuchProcess = 2147483644;

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"theseus-shell-{Guid.NewGuid():N}");
    private readonly CountingPlans _plans;
    private readonly BoardStore _boardFile;
    private readonly CountingBoard _board;
    private readonly CountingRuns _runs;
    private readonly FakeRegistry _registry = new();

    /// <summary>Builds the shell over empty temporary folders, with the clock at <paramref name="now"/>.</summary>
    public ShellFixture(DateTimeOffset now)
        : this(now, copyOf: null, window: null)
    {
    }

    /// <summary>
    /// Builds the shell over a copy of a data folder, its plans and its projects (<paramref name="copyOf"/> holds
    /// <c>data</c>, <c>plans</c> and <c>projects</c>), with no live session; over empty folders when it is null.
    /// </summary>
    public ShellFixture(DateTimeOffset now, string? copyOf)
        : this(now, copyOf is null ? null
            : DataFolderPaths.In(Path.Combine(copyOf, "data"), Path.Combine(copyOf, "plans"), Path.Combine(copyOf, "projects")), window: null)
    {
    }

    /// <summary>Builds the shell over a copy of a data folder, without the cards' own working folders: its plans name those where they are.</summary>
    /// <param name="now">What the clock says.</param>
    /// <param name="copyOf">The folder to copy.</param>
    /// <param name="leftStopping">A session an earlier run had asked to stop, and left before it did.</param>
    public ShellFixture(DateTimeOffset now, DataFolderPaths copyOf, string? leftStopping = null)
        : this(now, copyOf, window: null, leftStopping)
    {
    }

    /// <summary>
    /// Builds the shell over empty temporary folders, posting to <paramref name="window"/>, a real window's dispatcher,
    /// in place of <see cref="Dispatcher"/>. Build it on that dispatcher's thread.
    /// </summary>
    public ShellFixture(DateTimeOffset now, IUiDispatcher window)
        : this(now, copyOf: null, window)
    {
    }

    /// <summary>Builds the shell over empty temporary folders, where an earlier run had asked a session to stop and left before it did.</summary>
    public static ShellFixture LeftStopping(DateTimeOffset now, string session) => new(now, copyOf: null, window: null, session);

    private ShellFixture(DateTimeOffset now, DataFolderPaths? copyOf, IUiDispatcher? window, string? leftStopping = null)
    {
        Clock = new DutyTestClock(now);
        Folders = new ShellFolders(
            Folder("data"), Folder("install"), Folder("claude"), Path.Combine(_root, "claude.json"),
            Folder("stop-requests"), Folder("tells"), Folder("owner-questions"), Folder("permission-prompts"),
            Folder("claude-projects"), Folder("holdouts"), Path.Combine(_root, "claude", "settings.json"), Folder("reports"));
        Settings = new MemorySettingsStore { Settings = TheseusSettings.Default with { PlanDirectory = Folder("plans") } };

        if (copyOf is not null)
        {
            Copy(copyOf.Root, Folders.Data, except: [copyOf.Plans, copyOf.Projects, copyOf.Work]);
            Copy(copyOf.Plans, Settings.Settings.PlanDirectory);
            string projects = Folder("projects");
            Copy(copyOf.Projects, projects);
            Settings.Settings = new SettingsStore(Path.Combine(Folders.Data, "settings.json")).Read() with
            {
                PlanDirectory = Settings.Settings.PlanDirectory,
                ProjectsFolder = projects,
            };
        }
        _plans = new CountingPlans(Reads.Over<ISessionPlanFiles>(new PlanStore(Settings.Settings.PlanDirectory)));
        // A copied board is there to be timed, so it is saved as the app saves it, off the thread that asked.
        _boardFile = new BoardStore(Path.Combine(Folders.Data, "board.json"),
            durability: copyOf is null ? Durability.Durable : Durability.Deferred);
        _board = new CountingBoard(_boardFile);
        _runs = new CountingRuns(new WatchedRuns(new RunLog(Path.Combine(Folders.Data, "runs.jsonl")), Reads));
        Stores = new ShellStores(Folders, new DataFiles(Folders.Data), Clock, Health, Reads.Over<IProjectReadings>(new ProjectFilesOnDisk()),
            new ProjectFolderWatcher(TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1.5)),
            new Theseus.Model.Method.MethodInUse(new Theseus.Model.Method.MethodFolder(() => string.Empty, () => null),
                new Theseus.Infrastructure.Persistence.Method.MethodFolderText(), new Theseus.Model.Method.BuiltInMethod()),
            new NoTools());
        if (leftStopping is not null)
        {
            AskedToStop(leftStopping, string.Empty);
        }

        Stores.StopRequests = Reads.Over(Stores.StopRequests);
        Stores.Tells = Reads.Over(Stores.Tells);
        Stores.WorkflowActivity = Reads.Over(Stores.WorkflowActivity);
        Stores.WorkflowRuns = Reads.Over(Stores.WorkflowRuns);
        Stores.Desktop = Desktop;
        Stores.Terminals = () =>
        {
            Reads.Reading("the terminal windows");

            return [.. Terminals];
        };
        Stores.Focus = (_, tab) =>
        {
            Reads.Reading("the terminal windows");
            BroughtForward.Add(tab);

            return FocusOutcome.TabSelected;
        };
        Stores.TypeInTab = (_, _, _, _) =>
        {
            Reads.Reading("the terminal windows");

            return NudgeOutcome.TabNotConfirmed;
        };
        string launcher = Path.Combine(Folders.Install, "Theseus.Launcher.exe");
        File.WriteAllText(launcher, string.Empty);

        Launcher = new LaunchCoordinator(Sink, new FakeTerminals(), new FakeClaude(this), new FakeSessionIds(), _runs, Clock,
            $"theseus-test-{Guid.NewGuid():N}", launcher, Settings, Processes, Stores.CardEvents);
        BoardViewModel board = new(_plans, _board, Settings);
        Shell = new ShellViewModel(board, new SessionsViewModel(_registry, new FakeTitles()), Settings, Launcher, _runs,
            new FakeTodos(), new FakeColours(), new RunEndings(now), Folders, Stores, Clock, window ?? Dispatcher);
        Shell.Standup.Actions = new StandupActions(Desktop.TryCopy, name => Path.Combine(Folders.Reports, name), File.WriteAllText, Desktop.Open, Desktop.Open);
    }

    public StoreHealth Health { get; } = new();

    /// <summary>Slows the stores that go to disk at each read, and notes the reads made on the window's thread.</summary>
    public WatchedReads Reads { get; } = new();

    /// <summary>What the shell asked the desktop to open and copy; nothing is opened or copied.</summary>
    public RecordingDesktop Desktop { get; } = new();

    /// <summary>The terminal windows the shell finds on the desktop; the real ones are never looked at.</summary>
    public List<TerminalWindow> Terminals { get; } = [];

    /// <summary>The titles of the tabs the shell brought forward; no real terminal is touched.</summary>
    public ConcurrentBag<string?> BroughtForward { get; } = [];

    /// <summary>The shell under test.</summary>
    public ShellViewModel Shell { get; }

    /// <summary>The launch coordinator the shell starts cards through.</summary>
    public LaunchCoordinator Launcher { get; }

    /// <summary>The folders the shell was given.</summary>
    public ShellFolders Folders { get; }

    /// <summary>The stores the shell was given.</summary>
    public ShellStores Stores { get; }

    /// <summary>The clock the shell and the launcher read.</summary>
    public DutyTestClock Clock { get; }

    /// <summary>The settings, in memory.</summary>
    public MemorySettingsStore Settings { get; }

    /// <summary>Work the shell queued for the UI thread, run only when a test says.</summary>
    public QueuedDispatcher Dispatcher { get; } = new();

    /// <summary>The plan files the shell reads and writes.</summary>
    public PlanStore Plans => new(Settings.Settings.PlanDirectory);

    /// <summary>Every process the launcher asked to start; none is started.</summary>
    public RecordingProcesses Processes { get; } = new();

    /// <summary>What the launcher told the board about its launches.</summary>
    public RecordingSink Sink { get; } = new();

    /// <summary>The board's file.</summary>
    public string BoardFile => Path.Combine(Folders.Data, "board.json");

    /// <summary>Writes any change to the board still queued.</summary>
    public void FlushBoard() => _boardFile.Flush();

    /// <summary>Calls made to the plan, board and run stores since the last <see cref="ResetCounts"/>.</summary>
    public int StoreCalls => _plans.Calls + _board.Calls + _runs.Calls;

    /// <summary>Reads of plan files made on the thread this was built on, which stands for the window's.</summary>
    public int PlanReadsOnTheWindow => _plans.ReadsOnTheWindow;

    /// <summary>The runs the launcher recorded.</summary>
    public IReadOnlyList<SessionRun> Runs => _runs.Read();

    /// <summary>Puts a card on the board, in a working folder that exists, as the board's own files would hold it.</summary>
    public string Card(string key, string? lastSessionId = null, string? resumes = null)
    {
        string work = Folder(Path.Combine("work", key));
        _plans.Write(key, new SessionPlan(1, $"Card {key}", "#208DD7", work, [], resumes, Clock.UtcNow.ToString("O"), "Carry on."));
        _board.Write([.. _board.Read(), new WorkstreamSidecar(key, "New", false, false, false, true, [], null, lastSessionId,
            Clock.UtcNow, Clock.UtcNow) { Area = string.Empty }]);

        return work;
    }

    /// <summary>Says a Claude Code session is running, as the session registry would.</summary>
    public void Live(string sessionId, string status, DateTimeOffset since, string? name = null, string? folder = null) =>
        _registry.Sessions.Add(new LiveSession(NoSuchProcess, sessionId, folder, name ?? $"tab-{Guid.NewGuid():N}", status, "cli", since,
            Clock.UtcNow, since));

    /// <summary>Says a Claude Code session has ended, as the session registry would once its process exits.</summary>
    public void Gone(string sessionId) => _registry.Sessions.RemoveAll(session => session.SessionId == sessionId);

    /// <summary>Asks a session to stop, and has it told, as an earlier press of Stop would.</summary>
    public void AskedToStop(string sessionId, string key)
    {
        Stores.StopRequests.Write(new PendingStopRequest(sessionId, key, key, "Stop.", Clock.UtcNow.AddMinutes(-20), Clock.UtcNow.AddHours(12)));
        Stores.StopRequests.Claim(sessionId, Clock.UtcNow.AddMinutes(-19));
    }

    /// <summary>Records a run of a card, started when this says, that crashed.</summary>
    public void RanAndCrashed(string key, DateTimeOffset started) =>
        _runs.Append(new SessionRun(Guid.NewGuid(), Guid.NewGuid().ToString(), key, _root, null, SessionLaunchMode.Resume, "Carry on.", key, "#208DD7",
            started, started.AddMinutes(1), null, null, 1, SessionExitReason.CrashedOrKilled));

    /// <summary>Records a run of a card, going since now, in a terminal window of this name.</summary>
    public void Ran(string key, string? window) =>
        _runs.Append(new SessionRun(Guid.NewGuid(), Guid.NewGuid().ToString(), key, _root, null, SessionLaunchMode.Resume, "Carry on.", key, "#208DD7",
            Clock.UtcNow, null, null, null, null, SessionExitReason.Unknown) { WindowName = window });

    /// <summary>What the session in the last tab started is told as it opens, collected as its launcher collects it.</summary>
    public string? OpeningOfTheLastTab() => RedeemLastTab(NoSuchProcess)?.Prompt;

    /// <summary>Starts a card in a tab, and returns what the tab collects, as its own launcher redeems the ticket.</summary>
    public LaunchSpec StartInATab(string key)
    {
        Launcher.Launch(Shell.Board.Card(key)!.Workstream);

        return RedeemLastTab(Environment.ProcessId) ?? throw new AssertionException($"{key}'s tab was given nothing to run");
    }

    private LaunchSpec? RedeemLastTab(int processId)
    {
        string[] arguments = [.. Processes.Started.Last().Arguments];
        using LauncherPipeClient tab = LauncherPipeClient.Connect(arguments[Array.IndexOf(arguments, "--pipe") + 1], TimeSpan.FromSeconds(10));

        return tab.Redeem(arguments[Array.IndexOf(arguments, "--ticket") + 1], processId);
    }

    /// <summary>Registers Theseus's stop hook in the temporary Claude Code settings, so a stop is asked of the session.</summary>
    public void InstallHook() =>
        File.WriteAllText(Folders.HookSettings, HookInstallation.Snippet(Path.Combine(Folders.Install, "Theseus.Hook.exe")));

    /// <summary>Starts counting store calls again from nothing.</summary>
    public void ResetCounts()
    {
        _plans.Calls = 0;
        _plans.ReadsOnTheWindow = 0;
        _board.Calls = 0;
        _runs.Calls = 0;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _boardFile.Flush();
        Shell.Duties = null;

        try
        {
            foreach (string file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(_root, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void Copy(string from, string to, params IReadOnlyList<string> except)
    {
        Directory.CreateDirectory(to);
        Parallel.ForEach(Directory.GetFiles(from), file => File.Copy(file, Path.Combine(to, Path.GetFileName(file)), overwrite: true));

        foreach (string folder in Directory.GetDirectories(from).Except(except, StringComparer.OrdinalIgnoreCase))
        {
            Copy(folder, Path.Combine(to, Path.GetFileName(folder)));
        }
    }

    private string Folder(string name)
    {
        string path = Path.Combine(_root, name);
        Directory.CreateDirectory(path);

        return path;
    }

    /// <summary>Queues what the shell posts to the UI thread, from any thread.</summary>
    public sealed class QueuedDispatcher : IUiDispatcher
    {
        private readonly ConcurrentQueue<Action> _queued = new();

        /// <summary>How many posts wait.</summary>
        public int Waiting => _queued.Count;

        /// <inheritdoc />
        public void Post(Action action) => _queued.Enqueue(action);

        /// <inheritdoc />
        public void PostAfterLayout(Action action) => _queued.Enqueue(action);

        /// <inheritdoc />
        public void PostWhenIdle(Action action) => _queued.Enqueue(action);

        /// <summary>Runs what waits, and what that queues in turn; how many it ran.</summary>
        public int RunAll()
        {
            int ran = 0;

            while (_queued.TryDequeue(out Action? action))
            {
                action();
                ran++;
            }

            return ran;
        }
    }

    /// <summary>Records each process start and starts nothing.</summary>
    public sealed class RecordingProcesses : IProcessRunner
    {
        /// <summary>The starts asked for, in order.</summary>
        public List<ProcessStartRequest> Started { get; } = [];

        /// <summary>How long each start takes, as a terminal's would; unset, none.</summary>
        public Func<TimeSpan>? Takes { get; set; }

        /// <summary>What a start throws, as a terminal Windows will not start does; unset, nothing.</summary>
        public Exception? Refuses { get; set; }

        /// <inheritdoc />
        public IProcessHandle Start(ProcessStartRequest request)
        {
            if (Takes is { } takes)
            {
                Thread.Sleep(takes());
            }

            if (Refuses is { } refusal)
            {
                throw refusal;
            }

            lock (Started)
            {
                Started.Add(request);
            }

            return new NoProcess();
        }

        private sealed class NoProcess : IProcessHandle
        {
            public int ProcessId => NoSuchProcess;

            public int WaitForExit() => 0;

            public void Dispose()
            {
            }
        }
    }

    /// <summary>Records what the launcher reports.</summary>
    public sealed class RecordingSink : ILaunchEventSink
    {
        /// <summary>Each report, as a line.</summary>
        public List<string> Said { get; } = [];

        public void ShimConnected(string ticket, int shimProcessId) => Said.Add("connected");

        public void TicketRefused(string ticket, string reason) => Said.Add($"refused: {reason}");

        public void TicketLapsed(string ticket, string workstreamKey) => Said.Add($"lapsed: {workstreamKey}");

        public void Started(string ticket, StartedPayload payload) => Said.Add("started");

        public void Reminted(string ticket, RemintedPayload payload) => Said.Add("reminted");

        public void Exited(string ticket, ExitedPayload payload) => Said.Add("exited");

        public void Disconnected(string ticket) => Said.Add("disconnected");
    }

    private sealed class CountingPlans(ISessionPlanFiles inner) : ISessionPlanFiles
    {
        private readonly int _window = Environment.CurrentManagedThreadId;

        public int Calls { get; set; }

        public int ReadsOnTheWindow { get; set; }

        public IReadOnlyList<string> Keys() => Read(inner.Keys);

        public string PathFor(string key) => inner.PathFor(key);

        public SessionPlan? TryRead(string key) => Read(() => inner.TryRead(key));

        public void Write(string key, SessionPlan plan) => Count(() => inner.Write(key, plan));

        public bool TryAdd(string key, SessionPlan plan) => Count(() => inner.TryAdd(key, plan));

        public void Update(string key, Func<SessionPlan, SessionPlan> change) => Count(() => inner.Update(key, change));

        public Exception? UpdateOrKeep(string key, Func<SessionPlan, SessionPlan> change) => Count(() => inner.UpdateOrKeep(key, change));

        public void Delete(string key) => Count(() => inner.Delete(key));

        private T Read<T>(Func<T> call)
        {
            if (Environment.CurrentManagedThreadId == _window)
            {
                ReadsOnTheWindow++;
            }

            return Count(call);
        }

        private T Count<T>(Func<T> call)
        {
            Calls++;

            return call();
        }

        private void Count(Action call)
        {
            Calls++;
            call();
        }
    }

    private sealed class CountingBoard(IBoardRepository inner) : IBoardRepository
    {
        public int Calls { get; set; }

        public IReadOnlyList<WorkstreamSidecar> Read()
        {
            Calls++;

            return inner.Read();
        }

        public void Write(IReadOnlyList<WorkstreamSidecar> sidecars)
        {
            Calls++;
            inner.Write(sidecars);
        }
    }

    private sealed class CountingRuns(IRunLog inner) : IRunLog
    {
        public int Calls { get; set; }

        public void Append(SessionRun run)
        {
            Calls++;
            inner.Append(run);
        }

        public void AppendEnd(params IReadOnlyList<RunEnd> ends)
        {
            Calls++;
            inner.AppendEnd(ends);
        }

        public IReadOnlyList<SessionRun> Read()
        {
            Calls++;

            return inner.Read();
        }
    }

    private sealed class FakeRegistry : IClaudeSessionRegistry
    {
        public List<LiveSession> Sessions { get; } = [];

        public SessionRegistrySnapshot Read() => new([.. Sessions], 0, 0);
    }

    private sealed class FakeTitles : IConsoleTitleReader
    {
        public string? Read(int processId) => null;
    }

    private sealed class FakeTodos : ISessionTodoReader
    {
        public IReadOnlyList<SessionTodo> Read(string? sessionId) => [];
    }

    private sealed class FakeColours : ITabColourAllocator
    {
        public string Allocate(ColourAllocationState state) => "#208DD7";
    }

    private sealed class FakeTerminals : ITerminalResolver
    {
        public TerminalResolution Resolve() => new(@"C:\terminal\wt.exe", TerminalSource.RunningInstance, 1);
    }

    /// <summary>Whether Claude Code is found on this machine.</summary>
    public bool HasClaudeCode { get; set; } = true;

    private sealed class FakeClaude(ShellFixture fixture) : IClaudeLocator
    {
        public string? Locate() => fixture.HasClaudeCode ? @"C:\claude\claude.exe" : null;
    }

    private sealed class FakeSessionIds : ISessionIdFactory
    {
        private int _next;

        public string Create() => $"00000000-0000-0000-0000-{++_next:D12}";
    }
}
