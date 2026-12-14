using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>All projects is a place Back and Forward return to, as the board and a project are.</summary>
[TestFixture]
public class BackThroughAllProjectsTests
{
    private const string Project = "a-project";

    private const string LeadsObjective =
        "## Phase 0: Start\n\n### Objective 0.1: Something\n- [ ] A criterion.\n\n**Pipeline:** feature\n"
        + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n| lead | lead | owner/lead | a-repo |\n";

    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));
        _projects = TestProjectsFolder.Create();
        _fixture.Card("lead");
        _projects.Write($"{Project}/{ProjectFile.FileName}", TestProjectsFolder.ProjectText("A project", body: LeadsObjective));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
        _fixture.Shell.Reconcile.Run();

        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return _fixture.Shell.OpenAllProjectsCommand.CanExecute(null);
        }, TimeSpan.FromSeconds(10)), Is.True, "All projects was never ready");
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    [Test]
    public void AProjectOpenedFromAllProjects_GoesBackToAllProjects_ThenToTheBoard()
    {
        ShellViewModel shell = _fixture.Shell;
        shell.OpenAllProjects();
        shell.OpenProject(Project);

        shell.GoBackCommand.Execute(null);
        bool allProjectsAfterOneBack = shell.IsAllProjectsOpen;
        shell.GoBackCommand.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That(allProjectsAfterOneBack, Is.True);
            Assert.That(shell.IsBoardShown, Is.True);
            Assert.That(shell.GoBackCommand.CanExecute(null), Is.False);
        });
    }

    [Test]
    public void BackFromAllProjects_ReturnsToTheProjectLeft_AndForwardReturnsToAllProjects()
    {
        ShellViewModel shell = _fixture.Shell;
        shell.OpenProject(Project);
        shell.OpenAllProjects();

        shell.GoBackCommand.Execute(null);
        bool projectAfterBack = shell.IsProjectOpen;
        shell.GoForwardCommand.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That(projectAfterBack, Is.True);
            Assert.That(shell.IsAllProjectsOpen, Is.True);
        });
    }

    [Test]
    public void TheBoardFromAllProjects_IsAJump_SoBackReturnsToAllProjects()
    {
        ShellViewModel shell = _fixture.Shell;
        shell.OpenAllProjects();
        shell.CloseProjectCommand.Execute(null);

        shell.GoBackCommand.Execute(null);

        Assert.That(shell.IsAllProjectsOpen, Is.True);
    }
}
