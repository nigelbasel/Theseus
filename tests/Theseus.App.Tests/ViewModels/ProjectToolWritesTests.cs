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
        string written = Task.Run(() => _fixture.Shell.WriteProjectFileFromTool(Project, text => text + "Written by a tool.\n"))
            .Wait(TimeSpan.FromSeconds(10)) ? File.ReadAllText(Path.Combine(_projects.Home(Project), ProjectFile.FileName)) : "the write waited";

        Assert.That(written, Does.EndWith("Written by a tool.\n"));
        Assert.That(_fixture.Shell.ProjectReadingOf(Project)!.Text, Is.EqualTo(written));

        _fixture.Shell.WriteProjectFileFromTool(Project, text => text + "And again.\n");
        string third = _fixture.Shell.WriteProjectFileFromTool(Project, text => text + "And a third time.\n");

        Assert.That(third, Does.EndWith("Written by a tool.\nAnd again.\nAnd a third time.\n"));
    }
}
