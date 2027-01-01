using Theseus.App.ViewModels;
using Theseus.Model.Duties;
using Theseus.Model.Links;
using Theseus.Tests.Projects;
using static Theseus.Tests.Projects.ProjectViewFixtures;

namespace Theseus.Tests.ViewModels;

/// <summary>The overnight queue wakes a card left idle with only its piece's lessons to write.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[NonParallelizable]
public class LessonsOwedOvernightTests
{
    private const string Session = "11111111-1111-1111-1111-111111111111";
    private static readonly DateTimeOffset Nine = new(2026, 12, 31, 9, 0, 0, TimeSpan.Zero);

    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;
    private DutyBook _book = null!;

    private ShellViewModel Shell => _fixture.Shell;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(Nine);
        _projects = TestProjectsFolder.Create();
        _fixture.Card(ACard, Session);
        _fixture.Live(Session, "idle", Nine.AddHours(-5));
        _fixture.Settings.Settings = _fixture.Settings.Settings with
        {
            ProjectsFolder = _projects.Folder,
            Duties = _fixture.Settings.Settings.Duties with { QueueProjects = [OneProject] },
        };
        _book = new DutyBook(new DutyStore(Path.Combine(_fixture.Folders.Data, "duties.json")), _fixture.Clock, TimeZoneInfo.Utc);
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    [Test]
    public void AnIdleCard_WhoseDonePieceOwesItsLessons_IsResumed()
    {
        Shell.Chains = new ChainsViewModel(new LinkBook(new LinkStateStore(Path.Combine(_fixture.Folders.Data, "links.json")), _fixture.Clock),
            () => [.. Shell.Board.Cards], () => "briefs", Shell.Refresh, _ => { });
        WriteOne(_projects, "feature", Files("plan.md"));
        RefreshUntil(() => Shell.Board.Card(ACard)?.Workstream.Project == OneProject && _fixture.Stores.DoneBeforeLessons.AsksFor(OneProject, APiece));
        WriteOne(_projects, "feature", Files("plan.md"), objectiveDone: true);
        Shell.Duties = _book;

        RefreshUntil(() =>
        {
            // A refresh leaves an open session's card with no time it went idle at, without which the queue refuses it.
            Shell.Board.Card(ACard)!.LifecycleSinceUtc = Nine.AddHours(-5);
            Shell.TickDuties();

            return _book.QueueRecordFor(ACard)?.StatusAtResume.StartsWith("Lessons owed", StringComparison.Ordinal) == true;
        });
    }

    private void RefreshUntil(Func<bool> isSo) => Assert.That(SpinWait.SpinUntil(() =>
    {
        Shell.Reconcile.Run();
        _fixture.Dispatcher.RunAll();

        return isSo();
    }, TimeSpan.FromSeconds(10)), Is.True, $"the queue last resumed it at {_book.QueueRecordFor(ACard)?.StatusAtResume ?? "nothing"}");
}
