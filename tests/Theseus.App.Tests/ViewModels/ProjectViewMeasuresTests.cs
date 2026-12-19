using Theseus.App.ViewModels;
using Theseus.Model.Settings;
using Theseus.Tests.Projects;
using static Theseus.Tests.Projects.ProjectViewFixtures;

namespace Theseus.Tests.ViewModels;

/// <summary>The Measures tab among the project view's tabs.</summary>
[TestFixture]
public class ProjectViewMeasuresTests
{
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
    public void ChoosingMeasures_ShowsNoWork_AndSelectsNothing()
    {
        ProjectViewModel view = _views.Theseus();
        view.Select(view.AllNodes.First());

        view.IsMeasures = true;

        Assert.That((view.IsMeasures, view.IsShowingWork, view.IsGroupedByFlow, view.IsGroupedByObjectives), Is.EqualTo((true, false, false, false)));
        Assert.That(view.Selection, Is.Null);
        Assert.That(view.ShownRounds, Is.Empty);
    }

    [Test]
    public void ChoosingMeasures_ReadsThem()
    {
        ProjectViewModel view = _views.Theseus();

        view.IsMeasures = true;

        Assert.That(() => view.Measures.Summary, Does.Contain("came right").Or.StartWith("No step").After(5000, 20));
    }

    [Test]
    public void Measures_IsNotKeptAcrossARestart_AndTheViewOfTheWorkIs()
    {
        ProjectViewModel view = _views.Theseus();
        view.IsGroupedByObjectives = true;

        view.IsMeasures = true;

        Assert.That(_views.Settings.Settings.ProjectGrouping[TheseusProject], Is.EqualTo(ProjectViewGrouping.Objectives));
        Assert.That(_views.Theseus().IsGroupedByObjectives, Is.True);
    }

    [Test]
    public void LeavingMeasuresByItsTab_GoesBackToTheLastViewOfTheWork()
    {
        ProjectViewModel view = _views.Theseus();
        view.IsGroupedByFlow = true;
        view.IsMeasures = true;

        view.IsGroupedByFlow = true;

        Assert.That((view.IsGroupedByFlow, view.IsMeasures, view.IsShowingWork), Is.EqualTo((true, false, true)));
    }

    [Test]
    public void ARefresh_StaysOnMeasures()
    {
        ProjectViewModel view = _views.Theseus();
        view.IsMeasures = true;

        _views.Theseus(previous: view);

        Assert.That(view.IsMeasures, Is.True);
    }

    [Test]
    public void FollowingALinkToAPiece_LeavesMeasures_ForTheLastViewOfTheWork()
    {
        ProjectViewModel view = _views.Theseus();
        view.IsGroupedByObjectives = true;
        view.IsMeasures = true;

        view.GoToPiece(view.AllNodes.First().Name);

        Assert.That(view.IsGroupedByObjectives, Is.True);
        Assert.That(view.Selection, Is.Not.Null);
    }

    [Test]
    public void FollowingALinkToAnObjective_LeavesMeasures_AndSelectsItsHeading()
    {
        ProjectViewModel view = _views.Theseus();
        view.IsGroupedByObjectives = true;
        view.IsMeasures = true;

        view.GoToObjective("1.1");

        Assert.That((view.Selection as ObjectiveHeadingViewModel)?.Number, Is.EqualTo("1.1"));
    }
}
