using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// A project tool's write runs on the tool's thread: it needs nothing from the window's thread, so a slow disk holds the
/// tool and never the window, and the next tool call sees the file as written before the board does.
/// </summary>
[TestFixture]
public class ProjectToolWritesTests
{
    private const string Project = "a-project";

    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero));
        _projects = TestProjectsFolder.Create();
        _projects.Write($"{Project}/{ProjectFile.FileName}", TestProjectsFolder.ProjectText("A project"));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
        _fixture.Shell.Reconcile.Run();

        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return _fixture.Shell.ProjectReadingOf(Project) is { IsReadable: true };
        }, TimeSpan.FromSeconds(10)), Is.True, "the project never read");
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    [Test]
    public void AToolsWrite_IsMadeWithoutTheWindowsThread_AndTheNextCallSeesIt()
    {
        string File() => System.IO.File.ReadAllText(Path.Combine(_projects.Home(Project), ProjectFile.FileName));
        DateOnly today = new(2026, 12, 9);
        bool isWritten = Task.Run(() => _fixture.Shell.ChangeProjectFromTool(Project, plan => plan.RecordDecision(today, "By a tool", "card")))
            .Wait(TimeSpan.FromSeconds(10));

        Assert.That(isWritten, Is.True, "the write waited");
        Assert.That(File(), Does.Contain("| 2026-12-09 | By a tool | card |"));
        Assert.That(_fixture.Shell.ProjectReadingOf(Project)!.Text, Is.EqualTo(File()));

        _fixture.Shell.ChangeProjectFromTool(Project, plan => plan.RecordDecision(today, "And again", "card"));
        _fixture.Shell.ChangeProjectFromTool(Project, plan => plan.RecordDecision(today, "And a third time", "card"));

        Assert.That(File(), Does.Contain("| By a tool | card |\n| 2026-12-09 | And again | card |\n| 2026-12-09 | And a third time | card |"));
    }
}
