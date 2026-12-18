using Theseus.App.ViewModels;
using Theseus.Model.Duties;
using Theseus.Tests.Projects;
using static Theseus.Tests.Projects.ProjectViewFixtures;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// A project file lists its cards' duties under their objective, and a file that cannot be written at a look is left for
/// the next one. Built over the real shell, temporary folders and fakes.
/// </summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[NonParallelizable]
public sealed class ProjectDutyLinesTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;

    private ShellViewModel Shell => _fixture.Shell;

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    [Test]
    public void ALook_WritesTheDuty_IntoItsCardsProject()
    {
        Build();

        Shell.TickDuties();

        string file = Path.Combine(_projects.Home(OneProject), "project.md");
        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return File.ReadAllText(file).Contains("Check in", StringComparison.Ordinal);
        }, TimeSpan.FromSeconds(10)), Is.True, "the duty is written into its project");
    }

    [Test]
    public void ALook_AtAProjectWhoseFolderIsGone_LeavesItsDutyLines_AndCarriesOn()
    {
        Build();
        Directory.Delete(_projects.Home(OneProject), recursive: true);

        Assert.DoesNotThrow(() =>
        {
            Shell.TickDuties();
            SpinWait.SpinUntil(() =>
            {
                _fixture.Dispatcher.RunAll();

                return false;
            }, TimeSpan.FromSeconds(2));
        });
        Assert.That(Shell.Duties!.Live.Single().Name, Is.EqualTo("Check in"), "the duties themselves are kept");
    }

    [Test]
    public void ClearingTheDuties_LeavesNothingToLookAt()
    {
        Build();
        Shell.Duties = null;
        Directory.Delete(_projects.Home(OneProject), recursive: true);

        Assert.DoesNotThrow(Shell.TickDuties);
    }

    private void Build()
    {
        _fixture = new ShellFixture(Nine);
        _projects = TestProjectsFolder.Create();
        _fixture.Card(ACard);
        WriteOne(_projects, "feature");
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
        Shell.Reconcile.Run();

        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.Board.Card(ACard)?.Workstream.Project == OneProject;
        }, TimeSpan.FromSeconds(10)), Is.True, "the card was never placed in the project");

        DutyBook book = new(new DutyStore(Path.Combine(_fixture.Folders.Data, "duties.json")), _fixture.Clock, TimeZoneInfo.Utc);
        book.Set(ACard, "Check in", "Say how it went.", DutyCadence.Every(TimeSpan.FromHours(5)), DutyEnd.Never, null);
        Shell.Duties = book;
    }
}
