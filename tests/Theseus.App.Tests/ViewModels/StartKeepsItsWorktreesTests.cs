using Theseus.Model.Projects;
using Theseus.Tests.Projects;
using Theseus.Tests.Worktrees;

namespace Theseus.Tests.ViewModels;

/// <summary>A start writes the worktrees made for its card into the card's plan, with real git.</summary>
[TestFixture]
public class StartKeepsItsWorktreesTests
{
    private const string Project = "a-project";

    private const string Objective =
        "## Phase 0: Start\n\n### Objective 0.1: Something\n- [ ] A criterion.\n\n**Pipeline:** feature\n"
        + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n| one | one | owner/one | a-repo |\n";

    private ScratchRepos _repos = null!;
    private TestProjectsFolder _projects = null!;
    private ShellFixture _fixture = null!;

    private string Worktree => Path.Combine(_repos.Worktrees, "one", "a-repo");

    [SetUp]
    public void SetUp()
    {
        _repos = new ScratchRepos();
        _repos.Repo("a-repo");
        _projects = TestProjectsFolder.Create();
        _projects.Write($"{Project}/{ProjectFile.FileName}", TestProjectsFolder.ProjectText("A project", body: Objective));
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 31, 9, 0, 0, TimeSpan.Zero));
        _fixture.Settings.Settings = _fixture.Settings.Settings with
        {
            ProjectsFolder = _projects.Folder, ClonesFolder = _repos.Clones, WorktreesFolder = _repos.Worktrees,
        };
        _fixture.Card("one");
        _fixture.Shell.Git = _repos.Git;
        _fixture.Shell.Reconcile.Run();

        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return _fixture.Shell.Board.Card("one")?.Workstream.Project == Project;
        }, TimeSpan.FromSeconds(10)), Is.True, "the card was never placed in the project");
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
        _repos.Dispose();
    }

    [Test]
    public void AStart_KeepsTheWorktreesMadeForIt_InTheCardsPlan()
    {
        _fixture.Shell.StartCardCommand.Execute(_fixture.Shell.Board.Card("one"));

        Assert.That((_fixture.Runs.Count, Directory.Exists(Worktree)), Is.EqualTo((1, true)), _fixture.Shell.Notice);
        Assert.That(_fixture.Plans.TryRead("one")!.AddDirs, Is.EqualTo(new[] { Worktree }));
    }

    [Test]
    public void AStartRefusedWhileThePlanCannotBeWritten_KeepsThem_WhenItIsStartedAgain()
    {
        using (new FileStream(_fixture.Plans.PathFor("one"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            _fixture.Shell.StartCardCommand.Execute(_fixture.Shell.Board.Card("one"));
        }

        int runsMeanwhile = _fixture.Runs.Count;
        _fixture.Shell.StartCardCommand.Execute(_fixture.Shell.Board.Card("one"));

        Assert.That((runsMeanwhile, _fixture.Runs.Count), Is.EqualTo((0, 1)), _fixture.Shell.Notice);
        Assert.That(_fixture.Plans.TryRead("one")!.AddDirs, Is.EqualTo(new[] { Worktree }));
    }
}
