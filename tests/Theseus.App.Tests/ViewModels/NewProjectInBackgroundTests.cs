using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>Starting a project gives the window back at once: its files and its lead card are written in the background, once.</summary>
[TestFixture]
public class NewProjectInBackgroundTests
{
    private const string Project = "ledger-export";

    private HeldReads _held = null!;
    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;

    private ShellViewModel Shell => _fixture.Shell;

    [SetUp]
    public void SetUp()
    {
        _held = new HeldReads();
        _projects = TestProjectsFolder.Create();
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 17, 13, 36, 0, TimeSpan.Zero));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
        Shell.Refresh();
        Shell.AskNewProject = (_, _, _) => new NewProjectDetails(Project, "Ledger export", "Export the ledger.", "me/ledger-export");
        Shell.ReadOffThread = _held.Run;
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    [Test]
    public void ANewProject_PressedTwice_IsStartedOnce_WithOneLeadCard()
    {
        Shell.NewProjectCommand.Execute(null);
        Shell.NewProjectCommand.Execute(null);
        bool isThereAtThePress = Directory.Exists(_projects.Home(Project));
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(isThereAtThePress, Is.False);
            Assert.That(File.Exists(Path.Combine(_projects.Home(Project), ProjectFile.FileName)), Is.True);
            Assert.That(Shell.Board.Cards, Has.Exactly(1).Items);
        });
    }

    [Test]
    public void AProjectThatCannotBeWritten_SaysSo_AndMakesNoCard()
    {
        Shell.NewProjectCommand.Execute(null);
        File.WriteAllText(_projects.Home(Project), "a file where its folder would go");
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(Shell.Notice, Does.Contain(Project));
            Assert.That(Shell.Notice, Does.Not.StartWith("Started"));
            Assert.That(Shell.Board.Cards, Is.Empty);
        });
    }
}
