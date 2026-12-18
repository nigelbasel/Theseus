using Theseus.App.ViewModels;

namespace Theseus.Tests.ViewModels;

/// <summary>The project tabs follow the board's filter: by the tags on the project's own card, and by Active only.</summary>
[TestFixture]
public class ProjectTabFilterTests
{
    private static (BoardFixture Fixture, ProjectTabFilterViewModel Tabs) Tabs(string? open = null)
    {
        BoardFixture fixture = new BoardFixture().With("alpha-card").Tag("alpha-card", "green");
        fixture.Board.Refresh();
        fixture.Card("alpha-card")!.Workstream = fixture.Card("alpha-card")!.Workstream with { Project = "alpha" };
        fixture.Card("alpha-card")!.Lifecycle = Theseus.Model.Domain.SessionLifecycle.Running;
        fixture.Board.Tags.SetProject("beta", ["blue"]);
        ProjectCardViewModel[] projects = [new("alpha", "Alpha"), new("beta", "Beta")];
        fixture.Board.ShowProjects(projects);
        ProjectTabFilterViewModel tabs = new(fixture.Board);
        tabs.Show([.. projects.Select(project => new ProjectTabViewModel(project.Name, project.Title, project.Name == open, null))]);

        return (fixture, tabs);
    }

    [Test]
    public void NoFilter_ShowsEveryTab_WithItsKey()
    {
        (_, ProjectTabFilterViewModel tabs) = Tabs();

        Assert.Multiple(() =>
        {
            Assert.That(tabs.Shown.Select(tab => (tab.Name, tab.Key)), Is.EqualTo(new[] { ("alpha", "Ctrl+1"), ("beta", "Ctrl+2") }));
            Assert.That(tabs.HiddenText, Is.Empty);
        });
    }

    [Test]
    public void ATag_DimsTheTabsWhoseOwnCardDoesNotHaveIt()
    {
        (BoardFixture fixture, ProjectTabFilterViewModel tabs) = Tabs();

        fixture.Board.Search.FilterByTag("blue");

        Assert.Multiple(() =>
        {
            Assert.That(tabs.Shown.Where(tab => tab.IsOutsideFilter).Select(tab => tab.Name), Is.EqualTo(new[] { "alpha" }));
            Assert.That(tabs.Shown[0].AutomationName, Does.Contain("Outside the filter"));
        });
    }

    [Test]
    public void ATagOnlyOnACardInsideTheProject_DoesNotKeepItsTab()
    {
        (BoardFixture fixture, ProjectTabFilterViewModel tabs) = Tabs();

        fixture.Board.Search.FilterByTag("green");

        Assert.That(tabs.Shown.Select(tab => tab.IsOutsideFilter), Is.All.True);
    }

    [Test]
    public void HideTheRest_HidesThem_AndTheKeysGoByWhatIsLeft()
    {
        (BoardFixture fixture, ProjectTabFilterViewModel tabs) = Tabs();
        fixture.Board.Search.FilterByTag("blue");

        fixture.Board.Search.HideRest = true;

        Assert.Multiple(() =>
        {
            Assert.That(tabs.Shown.Select(tab => (tab.Name, tab.Key)), Is.EqualTo(new[] { ("beta", "Ctrl+1") }));
            Assert.That(tabs.HiddenText, Is.EqualTo("1 project hidden"));
        });
    }

    [Test]
    public void ActiveOnly_HidesAProjectWithNothingActive()
    {
        (BoardFixture fixture, ProjectTabFilterViewModel tabs) = Tabs();

        fixture.Board.ShowsActiveOnly = true;

        Assert.That(tabs.Shown.Select(tab => tab.Name), Is.EqualTo(new[] { "alpha" }));
    }

    [Test]
    public void TheOpenTab_Stays_MarkedAsOutsideTheFilter()
    {
        (BoardFixture fixture, ProjectTabFilterViewModel tabs) = Tabs(open: "beta");

        fixture.Board.ShowsActiveOnly = true;

        Assert.Multiple(() =>
        {
            Assert.That(tabs.Shown.Select(tab => tab.Name), Is.EqualTo(new[] { "alpha", "beta" }));
            Assert.That(tabs.Shown[1].IsOutsideFilter, Is.True);
            Assert.That(tabs.HiddenText, Is.Empty);
        });
    }
}
