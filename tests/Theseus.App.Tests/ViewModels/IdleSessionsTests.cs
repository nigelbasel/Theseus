using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Locks;
using Theseus.Model.Projects;
using Theseus.Model.Reporting;
using Theseus.Model.Stopping;
using Theseus.Model.Terminal;
using Theseus.Model.Worktrees;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class IdleSessionsTests
{
    private const string Session = "a1b2c3d4-0000-4000-8000-000000000001";
    private const string Objective =
        "## Phase 0: Start\n\n### Objective 0.1: Something\n- [ ] A criterion.\n\n**Pipeline:** feature\n"
        + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n| lead | lead | owner/lead | a-repo |\n| piece | piece | owner/piece | a-repo |\n";

    private static readonly DateTimeOffset Nine = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;
    private LinkBook _links = null!;
    private List<string> _told = [];
    private List<string> _typed = [];
    private int _askedToStop;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(Nine);
        _told = [];
        _typed = [];
        _askedToStop = 0;
        _projects = TestProjectsFolder.Create();
        _projects.Write($"a-project/{ProjectFile.FileName}", TestProjectsFolder.ProjectText("A project", body: Objective));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
        _links = new LinkBook(new LinkStateStore(Path.Combine(_fixture.Folders.Data, "links.json")), _fixture.Clock);
        _fixture.Shell.Chains = new ChainsViewModel(_links, () => [.. _fixture.Shell.Board.Cards], () => "briefs", _fixture.Shell.Refresh, _ => { });
        _fixture.InstallHook();
        _fixture.Shell.RunsChecksItself = true;
        _fixture.Shell.ReadOffThread = read => Task.FromResult(read());
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    [Test]
    public void AProjectsSession_IdleForThirtyMinutes_IsWoken_AndThirtyMinutesLaterAskedToStop()
    {
        Idle("piece", TimeSpan.FromMinutes(30));
        IdleSessions sessions = Sessions(ConsoleTypingOutcome.Sent);

        sessions.Look(Piece(), []);

        Assert.That(_told, Is.EqualTo(new[] { IdleSpell.WakeText }));
        Assert.That(_askedToStop, Is.Zero);

        _fixture.Clock.UtcNow = Nine.AddMinutes(31);
        sessions.Look(Piece(), []);

        Assert.That(_askedToStop, Is.EqualTo(1));
        Assert.That(Kinds("piece"), Is.EqualTo(new[] { CardEventKind.WokenIdle, CardEventKind.AskedToEnd }));
    }

    [Test]
    public void AProjectsSession_ThatCannotBeWoken_IsNotAskedToStop()
    {
        Idle("piece", TimeSpan.FromMinutes(30));
        IdleSessions sessions = Sessions(ConsoleTypingOutcome.NotAttached);

        sessions.Look(Piece(), []);
        _fixture.Clock.UtcNow = Nine.AddMinutes(90);
        sessions.Look(Piece(), []);

        Assert.That(_told, Has.Count.EqualTo(1));
        Assert.That(_askedToStop, Is.Zero);
        Assert.That(Kinds("piece"), Is.Empty);
    }

    [Test]
    public void AnInstruction_WithdrawsTheStopOfTheSessionItIsFor_AndCountsAsWorkHandedIn()
    {
        Idle("piece", TimeSpan.FromMinutes(1));
        _fixture.Stores.CardEvents.Append(new CardEvent(Nine, "piece", "Ended") { Kind = CardEventKind.AskedToEnd });
        _fixture.Stores.StopRequests.Write(new PendingStopRequest(Session, "piece", "Piece", "Stop.", Nine, Nine.AddHours(1)));

        _fixture.Shell.Deliver("piece", "Carry on.");

        Assert.That(_fixture.Stores.StopRequests.Waiting(Session), Is.Null);
        Assert.That(Told(), Does.Contain("Carry on."));
        Assert.That(_fixture.Stores.CardEvents.For("piece").Select(each => each.Instruction), Is.EqualTo(new[] { null, "Carry on." }));
    }

    [Test]
    public void AnInstruction_LeavesAStopTheseusDidNotAskFor()
    {
        Idle("piece", TimeSpan.FromMinutes(1));
        _fixture.Stores.StopRequests.Write(new PendingStopRequest(Session, "piece", "Piece", "Stop.", Nine, Nine.AddHours(1)));

        _fixture.Shell.Deliver("piece", "Carry on.");

        Assert.That(_fixture.Stores.StopRequests.Waiting(Session), Is.Not.Null);
    }

    [TestCase(false, "Card piece is started with it.")]
    [TestCase(true, "Card piece is not running; it reads it in events() when it next starts.")]
    public void AnInstruction_StartsAStoppedCard_UnlessItsProjectIsStopped(bool projectStopped, string said)
    {
        _fixture.Card("piece");
        _fixture.Shell.Reconcile.Run();
        Place("piece");

        if (projectStopped)
        {
            _fixture.Settings.Settings = _fixture.Settings.Settings with
            {
                ProjectRunStates = new Dictionary<string, IReadOnlyList<string>> { ["a-project"] = [] },
            };
        }

        Assert.That(_fixture.Shell.Deliver("piece", "Carry on."), Is.EqualTo(said));
    }

    [TestCase("lead", "idle", true)]
    [TestCase("piece", "shell", true)]
    [TestCase("stray", "idle", false)]
    public void ALead_ASessionRunningACommand_OrACardInNoProject_IsLeftAlone(string card, string status, bool inProject)
    {
        Idle(card, TimeSpan.FromHours(5), status, inProject);

        Assert.That(Told(), Is.Null);
        Assert.That(Kinds(card), Is.Empty);
    }

    [Test]
    public void ASessionWaitingForALock_IsLeftAlone()
    {
        LockBook locks = new(new LockStateStore(Path.Combine(_fixture.Folders.Data, "locks.json")),
            new LockHistory(Path.Combine(_fixture.Folders.Data, "locks-history.jsonl")), new AlwaysAlive(), _fixture.Clock);
        _fixture.Shell.LockBook = locks;
        Request(locks, "another-session");
        Request(locks, Session);

        Idle("piece", TimeSpan.FromHours(5));

        Assert.That(locks.Snapshot().Any(ticket => ticket.SessionId == Session && !ticket.IsHolder), Is.True, "the test needs it queued");
        Assert.That(Told(), Is.Null);
    }

    [Test]
    public void AProjectsSession_ThatMergedItsWork_IsRemindedOnceToReport()
    {
        _links.Add(LinkKind.HandsOver, "lead", "piece");
        _links.Add(LinkKind.ReportsBack, "piece", "lead", "REPORT.md");
        _fixture.Shell.Git = new MergedGit();

        Idle("piece", TimeSpan.FromMinutes(5));
        _fixture.Shell.Refresh();

        Assert.That(Told()?.Split(MergedWork.RemindText), Has.Length.EqualTo(2));
    }

    [Test]
    public void AProjectsSession_ThatReportsToNobody_IsNotRemindedOfItsMerge()
    {
        _fixture.Shell.Git = new MergedGit();

        Idle("piece", TimeSpan.FromMinutes(5));

        Assert.That(Told(), Is.Null);
    }

    [Test]
    public void AnIdleCardGivenMoreToDo_IsWokenToReadIt()
    {
        Idle("piece", TimeSpan.FromMinutes(1));

        Sessions(ConsoleTypingOutcome.Sent).WakeToRead(_fixture.Shell.Board.Card("piece")!);

        Assert.That(_typed, Is.EqualTo(new[] { StopRouting.HandInMarker }));
    }

    [Test]
    public void AnUnattendedSession_WhoseTurnEndedOnANetworkError_IsToldToCarryOn()
    {
        Unattend();
        EndedOnANetworkError();

        Idle("piece", TimeSpan.FromMinutes(2));

        Assert.That(Told(), Does.Contain(TransportResume.Text));
        Assert.That(Kinds("piece"), Does.Contain(CardEventKind.ToldToCarryOn));
    }

    [Test]
    public void ARefresh_ReadsHowAnIdleSessionsTurnEnded_OffTheWindowsThread()
    {
        Unattend();
        Idle("piece", TimeSpan.FromMinutes(2));
        string reading = string.Empty;
        _fixture.Shell.Reconcile.ShowReading = step =>
        {
            reading = step;

            return new Nothing();
        };
        _fixture.Shell.ReadOffThread = read =>
        {
            Action apply = read();

            if (reading == "lifecycles")
            {
                EndedOnANetworkError();
            }

            return Task.FromResult(apply);
        };

        _fixture.Shell.Refresh();

        Assert.That(Told(), Is.Null, "what the transcript said after it was read shows only if the window's thread read it again");
    }

    private void Unattend() =>
        _fixture.Settings.Settings = _fixture.Settings.Settings with { UnattendedProjects = ["a-project"] };

    private void EndedOnANetworkError()
    {
        string folder = Path.Combine(_fixture.Folders.ClaudeProjects, "a-folder");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, $"{Session}.jsonl"),
            """{"type":"assistant","isApiErrorMessage":true,"timestamp":"2026-12-10T08:58:00Z","message":{"content":[{"type":"text","text":"API Error: Unable to connect"}]}}""" + "\n");
    }

    private IdleSessions Sessions(ConsoleTypingOutcome woke) => new(new IdleSessionsShell
    {
        Stores = _fixture.Stores,
        Tell = (_, _, text) =>
        {
            _told.Add(text);

            return true;
        },
        StepOf = card => new StopStep(card.Title, card.Key, Session, "tab", ShellFixture.NoSuchProcess, card.Lifecycle, string.Empty, string.Empty),
        AskToStop = _ => _askedToStop++,
        Wake = (_, marker) =>
        {
            _typed.Add(marker);

            return woke;
        },
        IsLeftAlone = (_, _) => false,
        Links = () => [],
        WorkOf = _ => null,
        Git = () => new MergedGit(),
        OffThread = read =>
        {
            read()();

            return Task.CompletedTask;
        },
        Now = () => _fixture.Clock.UtcNow,
    });

    private IReadOnlyList<(WorkstreamCardViewModel Card, LiveSessionViewModel Session)> Piece() =>
        [(_fixture.Shell.Board.Card("piece")!, _fixture.Shell.Sessions.Find(Session)!)];

    private void Place(string card) =>
        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return _fixture.Shell.Board.Card(card)?.Workstream.Project == "a-project";
        }, TimeSpan.FromSeconds(10)), Is.True, $"{card} was never placed in the project");

    private void Idle(string card, TimeSpan since, string status = "idle", bool inProject = true)
    {
        string work = _fixture.Card(card, lastSessionId: Session);
        Directory.CreateDirectory(Path.Combine(work, ".git"));
        File.WriteAllText(Path.Combine(work, ".git", "HEAD"), $"ref: refs/heads/owner/{card}\n");
        _fixture.Live(Session, status, Nine - since);
        _fixture.Shell.Reconcile.Run();

        if (inProject)
        {
            Place(card);
        }

        _fixture.Shell.Refresh();
    }

    private static void Request(LockBook locks, string session) =>
        locks.Request(new LockRequest(LockNames.DevStack, session, "a stack", HoldMode.Session, SessionId: session));

    private string? Told() => _fixture.Stores.Tells.Waiting(Session)?.Text;

    private IEnumerable<CardEventKind> Kinds(string card) => _fixture.Stores.CardEvents.For(card).Select(each => each.Kind);

    private sealed class Nothing : IDisposable
    {
        public void Dispose()
        {
        }
    }

    private sealed class AlwaysAlive : ILockLiveness
    {
        public string? StartOf(int processId) => "alive";

        public bool IsSessionAlive(string sessionId) => true;
    }

    private sealed class MergedGit : IGit
    {
        public GitResult Run(string workingDirectory, params string[] arguments) => new(0,
            arguments[0] == "reflog" ? "abc\trefs/heads/owner/piece@{2026-12-10T08:00:00+00:00}\tcommit: The fix\n" : string.Empty, string.Empty);
    }
}
