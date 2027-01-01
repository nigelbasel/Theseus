using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>Putting many cards away gives the window back: they are saved together, and what to clear up is found in the background.</summary>
[TestFixture]
public class ProjectCardsPutAwayTests
{
    private const string Project = "a-project";

    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;

    private ShellViewModel Shell => _fixture.Shell;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 17, 13, 36, 0, TimeSpan.Zero));
        _projects = TestProjectsFolder.Create();
        _projects.Write($"{Project}/{ProjectFile.FileName}", TestProjectsFolder.ProjectText("A project"));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    [Test]
    public void ArchivingManyCards_ReadsAndWritesTheBoardNoMoreThanArchivingOne()
    {
        foreach (string key in new[] { "one", "two", "three", "four", "five" })
        {
            _fixture.Card(key);
        }

        Shell.Refresh();

        int one = CallsToArchive("one");
        int many = CallsToArchive("two", "three", "four", "five");

        Assert.Multiple(() =>
        {
            Assert.That(many, Is.EqualTo(one));
            Assert.That(Shell.Board.Everything.Where(card => card.IsArchived).Select(card => card.Key),
                Is.EquivalentTo(new[] { "one", "two", "three", "four", "five" }));
        });
    }

    [Test]
    public void ClearingUpAProject_PressedTwice_LooksForWhatToClearOnce_InTheBackground()
    {
        Shell.Reconcile.Run();
        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.Board.ProjectCards.Any(card => card is { Name: Project, OpenCommand: not null });
        }, TimeSpan.FromSeconds(10)), Is.True, "the project was never shown");
        Shell.Board.ProjectCards.First(card => card.Name == Project).OpenCommand!.Execute(null);
        HeldReads held = new();
        Shell.ReadOffThread = held.Run;
        Shell.Say(string.Empty);

        Shell.ProjectView!.Actions.ClearVerifiers(Project);
        Shell.ProjectView.Actions.ClearVerifiers(Project);
        (int underWay, string saidAtThePress) = (held.Waiting, Shell.Notice);
        held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(underWay, Is.EqualTo(1));
            Assert.That(saidAtThePress, Is.Empty);
            Assert.That(Shell.Notice, Is.EqualTo("No verifier card needs clearing up."));
        });
    }

    private int CallsToArchive(params string[] keys)
    {
        int before = _fixture.StoreCalls;
        Shell.Board.SetArchived(Shell.Board.CardsOf(keys), true);

        return _fixture.StoreCalls - before;
    }
}
