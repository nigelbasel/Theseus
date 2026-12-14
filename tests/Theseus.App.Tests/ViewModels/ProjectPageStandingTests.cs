using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Model.Settings;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// A stopped or stopping project says so on its own page, beside Let it run, and its Waits for you are held: they count
/// only while the project runs.
/// </summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public class ProjectPageStandingTests
{
    private static readonly DateTimeOffset SixDecember = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset EighthDecember = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private TestProjectsFolder _folder = null!;
    private ProjectViews _views = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = TestProjectsFolder.Create();
        _views = new ProjectViews(_folder);
    }

    [TearDown]
    public void TearDown() => _folder.Dispose();

    [Test]
    public void AStoppedProjectsPage_SaysStoppedSinceItsDate_AndOffersLetItRun()
    {
        ProjectViewModel view = View(Standing(_ => false));

        Assert.Multiple(() =>
        {
            Assert.That(view.IsHeld, Is.True);
            Assert.That(view.StandingText, Does.StartWith("⏸ ").And.Contains("6 Dec"));
            Assert.That(view.StartProjectLabel, Is.EqualTo(ProjectStanding.LetItRun));
            Assert.That(view.OffersStart, Is.True);
        });
    }

    [Test]
    public void AStoppingProjectsPage_SaysHowManySessionsAreStillToEnd()
    {
        ProjectViewModel view = View(Standing(key => key == "a"));

        Assert.That(view.StandingText, Does.Contain("1 of 2"));
    }

    [Test]
    public void AStoppedProjectsPage_ShowsNoWaitsForYou()
    {
        ProjectViewModel view = View(Standing(_ => false));

        Assert.That(view.Waits, Is.Empty);
    }

    [Test]
    public void ARunningProjectsPage_SaysNothingOfItsStanding_AndShowsItsWaits()
    {
        ProjectViewModel view = View(null);

        Assert.Multiple(() =>
        {
            Assert.That((view.IsHeld, view.StandingText, view.StartProjectLabel), Is.EqualTo((false, string.Empty, "Start the project")));
            Assert.That(view.Waits, Is.Not.Empty);
        });
    }

    private ProjectViewModel View(ProjectStanding? standing) => _views.BuildYourMarket(
        otherWaits: pieces => [new WaitItem(WaitKind.ChecksStuck, "The check cannot run.", [pieces.First(piece => piece.IsCurrentPiece).Name])],
        card: new ProjectCardViewModel(ProjectViewFixtures.BuildYourMarket, "BuildYourMarket MCP") { Standing = standing });

    private static ProjectStanding Standing(Func<string, bool> hasSession)
    {
        TheseusSettings settings = ProjectStops.Stop(TheseusSettings.Default, ProjectViewFixtures.BuildYourMarket, new ProjectStopping(SixDecember)) with
        {
            ProjectRunStates = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
            {
                [ProjectViewFixtures.BuildYourMarket] = ["a", "b"],
            },
        };

        return new ProjectStanding(settings, ProjectViewFixtures.BuildYourMarket, "BuildYourMarket MCP", hasSession, EighthDecember);
    }
}
