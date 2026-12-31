using Theseus.App.ViewModels;
using Theseus.Tests.Projects;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Stopping;

/// <summary>A card of a running project is marked as stopped by the owner at the press, and unmarked when its session could not be asked.</summary>
[TestFixture]
public class FailedStopOfAProjectsCardTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);
    private const string Session = "11111111-1111-1111-1111-111111111111";
    private const string Step = ProjectViewFixtures.ACard;

    private HeldReads _held = null!;
    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;

    private ShellViewModel Shell => _fixture.Shell;

    private WorkstreamCardViewModel Card => Shell.Board.Card(Step)!;

    [SetUp]
    public void SetUp()
    {
        _held = new HeldReads();
        _fixture = new ShellFixture(Now);
        _projects = TestProjectsFolder.Create();
        _fixture.Card(Step, Session);
        _fixture.InstallHook();
        ProjectViewFixtures.WriteOne(_projects, "feature");
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
        _fixture.Live(Session, "busy", Now.AddMinutes(-5));
        Shell.Refresh();
        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.Board.ProjectCards.Any(card => card.IsLive);
        }, TimeSpan.FromSeconds(10)), Is.True, "the project was never read");
        Shell.ConfirmProjectCard = (_, _) => true;
        Shell.OpenProject(ProjectViewFixtures.OneProject);
        Shell.ReadOffThread = _held.Run;
        _fixture.Stores.StopRequests = new UnwritableStopRequests(_fixture.Stores.StopRequests);
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    [Test]
    public void ItsOwnStop_TakesTheMarkBack()
    {
        Shell.StopCardCommand.Execute(Card);
        IReadOnlyList<string> marked = _fixture.Settings.Settings.CardsStoppedByOwner;
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(marked, Is.EqualTo(new[] { Step }));
            Assert.That(_fixture.Settings.Settings.CardsStoppedByOwner, Is.Empty);
        });
    }

    [Test]
    public void StopSelected_WhileItsOwnStopIsUnderWay_TakesTheMarkBack()
    {
        Shell.StopCardCommand.Execute(Card);
        Shell.ProjectView!.Select(Shell.ProjectView.AllNodes.Single(node => node.Piece.CardKey == Step));
        Shell.StopSelectedCommand.Execute(null);
        _held.LandAll();

        Assert.That(_fixture.Settings.Settings.CardsStoppedByOwner, Is.Empty);
    }
}
