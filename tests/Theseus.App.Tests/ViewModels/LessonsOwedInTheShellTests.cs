using Theseus.App.ViewModels;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;
using static Theseus.Tests.Projects.ProjectViewFixtures;

namespace Theseus.Tests.ViewModels;

/// <summary>On the board, work already done owes no lessons, and work done afterwards does.</summary>
[TestFixture]
public class LessonsOwedInTheShellTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 31, 9, 0, 0, TimeSpan.Zero);

    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;

    private ShellViewModel Shell => _fixture.Shell;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(Nine);
        _projects = TestProjectsFolder.Create();
        _fixture.Card(ACard);
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    [Test]
    public void WorkDoneWhenItsProjectIsFirstRead_StaysDone()
    {
        GiveLinks();
        WriteOne(_projects, "feature", Files("plan.md"), objectiveDone: true);
        Show();
        Refresh();

        Assert.That(State, Is.EqualTo(StageNodeState.Done));
    }

    [Test]
    public void WorkDoneAfterItsProjectWasFirstRead_OwesItsLessons()
    {
        GiveLinks();
        WriteOne(_projects, "feature", Files("plan.md"));
        Show();
        WriteOne(_projects, "feature", Files("plan.md"), objectiveDone: true);

        Assert.That(SpinWait.SpinUntil(() =>
        {
            Refresh();

            return State == StageNodeState.LessonsOwed;
        }, TimeSpan.FromSeconds(10)), Is.True, $"it is {State}");
    }

    [Test]
    public void UntilTheLinksAreRead_NothingIsNoted()
    {
        WriteOne(_projects, "feature", Files("plan.md"));
        Show();

        Assert.That(_fixture.Stores.DoneBeforeLessons.AsksFor(OneProject, APiece), Is.False);
    }

    private StageNodeState State => Shell.ProjectView!.AllNodes.Single().State;

    private void GiveLinks() => Shell.Chains = new ChainsViewModel(new LinkBook(new LinkStateStore(Path.Combine(_fixture.Folders.Data, "links.json")), _fixture.Clock),
        () => [.. Shell.Board.Cards], () => "briefs", Shell.Refresh, _ => { });

    private void Show()
    {
        Assert.That(SpinWait.SpinUntil(() =>
        {
            Refresh();

            return Shell.Board.Card(ACard)?.Workstream.Project == OneProject;
        }, TimeSpan.FromSeconds(10)), Is.True, "the card was never placed in the project");

        Shell.OpenProject(OneProject);
        Refresh();
    }

    private void Refresh()
    {
        Shell.Reconcile.Run();
        _fixture.Dispatcher.RunAll();
    }
}
