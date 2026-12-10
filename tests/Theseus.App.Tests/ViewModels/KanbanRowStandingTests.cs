using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Model.Settings;
using Theseus.Tests.Projects;
using Theseus.ViewModels.Primitives;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// A stopped or stopping project says so on its All projects row, beside Let it run, in what a screen reader says of it,
/// and its waits are held there as on its tab.
/// </summary>
[TestFixture]
public class KanbanRowStandingTests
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
    public void AStoppedProjectsRow_ShowsItsLine_AndLetItRunStartsTheProject()
    {
        ProjectCardViewModel card = Card(Standing());
        KanbanRowViewModel row = Row(card, waiting: 0);

        Assert.Multiple(() =>
        {
            Assert.That(row.IsHeld, Is.True);
            Assert.That(row.StandingText, Is.EqualTo("⏸ Stopped since 6 Dec"));
            Assert.That(row.LetItRunCommand, Is.SameAs(card.StartCommand));
        });
    }

    [Test]
    public void AStoppedProjectsRow_HasNoWaits_AndSaysItsStandingToAScreenReader()
    {
        KanbanRowViewModel row = Row(Card(Standing()), waiting: 2);

        Assert.Multiple(() =>
        {
            Assert.That(row.HasWaits, Is.False);
            Assert.That(row.AutomationName, Does.Contain("Stopped since 6 Dec").And.Not.Contains("waiting for you"));
        });
    }

    [Test]
    public void ARunningProjectsRow_CountsItsWaits_AndSaysNoStanding()
    {
        KanbanRowViewModel row = Row(Card(null), waiting: 2);

        Assert.Multiple(() =>
        {
            Assert.That((row.IsHeld, row.StandingText, row.HasWaits), Is.EqualTo((false, string.Empty, true)));
            Assert.That(row.AutomationName, Does.Contain("2 waiting for you"));
        });
    }

    private static ProjectCardViewModel Card(ProjectStanding? standing) =>
        new(ProjectViewFixtures.TheseusProject, "Theseus") { Standing = standing, StartCommand = new Command(_ => { }) };

    private KanbanRowViewModel Row(ProjectCardViewModel card, int waiting) =>
        KanbanViewModel.Build(
            [new KanbanProjectSource(ProjectViewFixtures.TheseusProject, "Theseus", _views.Theseus()) { WaitingCount = waiting, Card = card }],
            _views.Settings, _ => null, _ => { }, (_, _) => { }).Rows.Single();

    private static ProjectStanding Standing() =>
        new(ProjectStops.Stop(TheseusSettings.Default, ProjectViewFixtures.TheseusProject, new ProjectStopping(SixDecember)),
            ProjectViewFixtures.TheseusProject, "Theseus", _ => false, EighthDecember);
}
