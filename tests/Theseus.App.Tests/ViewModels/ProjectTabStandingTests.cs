using Theseus.App.ViewModels;
using Theseus.Infrastructure.Persistence.Projects;
using Theseus.Model.Projects;
using Theseus.Model.Settings;
using Theseus.Tests.Projects;
using static Theseus.Tests.Projects.ProjectViewFixtures;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// A stopped or stopping project says so on its tab, in its mark, tooltip and name, and on its card beside Let it run, and
/// its Stop cannot be pressed twice while its sessions still hand over.
/// </summary>
[TestFixture]
public class ProjectTabStandingTests
{
    private static readonly DateTimeOffset SixDecember = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset EighthDecember = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private TestProjectsFolder _folder = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = TestProjectsFolder.Create();
        WriteTheseus(_folder);
    }

    [TearDown]
    public void TearDown() => _folder.Dispose();

    [Test]
    public void AStoppedProjectsTab_SaysStoppedSinceItsDate_InItsTooltipAndName()
    {
        ProjectTabViewModel tab = Tab(Standing(_ => false));

        Assert.Multiple(() =>
        {
            Assert.That(tab.IsHeld, Is.True);
            Assert.That(tab.AutomationName, Is.EqualTo("Theseus bootstrap, Stopped since 6 Dec"));
            Assert.That(tab.ToolTip, Is.EqualTo($"Open Theseus bootstrap (Ctrl+1){Environment.NewLine}Theseus bootstrap is stopped since 6 Dec: Let it run to start it again."));
        });
    }

    [Test]
    public void AStoppingProjectsTab_SaysHowManySessionsAreStillToEnd()
    {
        ProjectTabViewModel tab = Tab(Standing(key => key == "a"));

        Assert.That(tab.AutomationName, Is.EqualTo("Theseus bootstrap, Stopping: 1 of 2 sessions still to end"));
    }

    [Test]
    public void AStoppedProjectsWaits_GiveItsTabNoDot()
    {
        ProjectCardViewModel card = new ProjectCardViewModel(TheseusProject, "Theseus bootstrap") { Standing = Standing(_ => false) };

        ProjectTabViewModel tab = ProjectTabViewModel.For(new ProjectFileRepository().ReadAll(_folder.Folder), "elsewhere", _ => null,
            waitsOf: _ => 2, cardFor: _ => card).Single();

        Assert.That((tab.HasWaiting, tab.AutomationName), Is.EqualTo((false, "Theseus bootstrap, Stopped since 6 Dec")));
    }

    [Test]
    public void ARunningProjectsTab_IsAsBefore()
    {
        ProjectTabViewModel tab = Tab(null);

        Assert.That((tab.IsHeld, tab.AutomationName, tab.ToolTip), Is.EqualTo((false, "Theseus bootstrap", "Open Theseus bootstrap (Ctrl+1)")));
    }

    [Test]
    public void AStoppedProjectsCard_ShowsItsLine_BesideLetItRun()
    {
        ProjectCardViewModel card = new ProjectCardViewModel(TheseusProject, "Theseus bootstrap") { Standing = Standing(_ => false) };

        Assert.That((card.ShowsStanding, card.StandingLine, card.IsStopping), Is.EqualTo((true, "⏸ Stopped since 6 Dec", false)));
    }

    [Test]
    public void AStoppingProjectsCard_SaysStopWasPressedAlready_OnItsStop()
    {
        ProjectCardViewModel card = new ProjectCardViewModel(TheseusProject, "Theseus bootstrap") { Standing = Standing(_ => true) };

        Assert.Multiple(() =>
        {
            Assert.That(card.IsStopping, Is.True);
            Assert.That(card.StandingLine, Is.EqualTo("⏸ Stopping: 2 of 2 sessions still to end"));
            Assert.That(card.StopToolTip, Is.EqualTo("Theseus bootstrap is stopping: 2 of 2 sessions still to end. Stop was pressed already."));
        });
    }

    private static ProjectStanding Standing(Func<string, bool> hasSession)
    {
        TheseusSettings settings = ProjectStops.Stop(TheseusSettings.Default, TheseusProject, new ProjectStopping(SixDecember)) with
        {
            ProjectRunStates = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase) { [TheseusProject] = ["a", "b"] },
        };

        return new ProjectStanding(settings, TheseusProject, "Theseus bootstrap", hasSession, EighthDecember);
    }

    private ProjectTabViewModel Tab(ProjectStanding? standing)
    {
        ProjectCardViewModel card = new ProjectCardViewModel(TheseusProject, "Theseus bootstrap") { Standing = standing };

        return ProjectTabViewModel.For(new ProjectFileRepository().ReadAll(_folder.Folder), "elsewhere", _ => null, cardFor: _ => card).Single();
    }
}
