using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Locks;
using Theseus.Model.Projects;
using Theseus.Model.Reporting;
using Theseus.Model.Stopping;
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

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(Nine);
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

        Assert.That(Told(), Does.Contain(IdleSpell.WakeText));
        Assert.That(_fixture.Stores.StopRequests.Waiting(Session), Is.Null);

        _fixture.Clock.UtcNow = Nine.AddMinutes(31);
        _fixture.Shell.Refresh();

        Assert.That(_fixture.Stores.StopRequests.Waiting(Session)?.WorkstreamKey, Is.EqualTo("piece"));
        Assert.That(Kinds("piece"), Is.EqualTo(new[] { CardEventKind.WokenIdle, CardEventKind.AskedToEnd }));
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

        Assert.That(Told(), Does.Contain(MergedWork.RemindText));
        Assert.That(Kinds("piece"), Is.EqualTo(new[] { CardEventKind.RemindedToReport }));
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
        List<string> typed = [];
        IdleSessions sessions = new(new IdleSessionsShell
        {
            Stores = _fixture.Stores,
            Tell = (_, _, _) => true,
            StepOf = card => new StopStep(card.Title, card.Key, Session, "tab", ShellFixture.NoSuchProcess, card.Lifecycle, string.Empty, string.Empty),
            AskToStop = _ => { },
            Wake = (_, marker) => typed.Add(marker),
            IsLeftAlone = (_, _) => false,
            Links = () => [],
            WorkOf = _ => null,
            Git = () => new MergedGit(),
            OffThread = read => Task.FromResult(read()),
            Now = () => Nine,
        });

        sessions.WakeToRead(_fixture.Shell.Board.Card("piece")!);

        Assert.That(typed, Is.EqualTo(new[] { StopRouting.HandInMarker }));
    }

    private void Idle(string card, TimeSpan since, string status = "idle", bool inProject = true)
    {
        string work = _fixture.Card(card, lastSessionId: Session);
        Directory.CreateDirectory(Path.Combine(work, ".git"));
        File.WriteAllText(Path.Combine(work, ".git", "HEAD"), $"ref: refs/heads/owner/{card}\n");
        _fixture.Live(Session, status, Nine - since);
        _fixture.Shell.Reconcile.Run();

        if (inProject)
        {
            Assert.That(SpinWait.SpinUntil(() =>
            {
                _fixture.Dispatcher.RunAll();

                return _fixture.Shell.Board.Card(card)?.Workstream.Project == "a-project";
            }, TimeSpan.FromSeconds(10)), Is.True, $"{card} was never placed in the project");
        }

        _fixture.Shell.Refresh();
    }

    private static void Request(LockBook locks, string session) =>
        locks.Request(new LockRequest(LockNames.DevStack, session, "a stack", HoldMode.Session, SessionId: session));

    private string? Told() => _fixture.Stores.Tells.Waiting(Session)?.Text;

    private IEnumerable<CardEventKind> Kinds(string card) => _fixture.Stores.CardEvents.For(card).Select(each => each.Kind);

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
