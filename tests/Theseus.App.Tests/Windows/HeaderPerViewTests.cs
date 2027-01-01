using System.Xml.Linq;
using Theseus.Tests.Conventions;

namespace Theseus.Tests.Windows;

/// <summary>
/// Every view's header is laid out the same: Find cards and its filters on a line of their own, then that view's own choices
/// at the top of the view, and no command in either.
/// </summary>
[TestFixture]
public class HeaderPerViewTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly Lazy<XDocument> Window = new(() => XDocument.Load(LooseXaml.SourceFile("MainWindow.xaml")));
    private static readonly Lazy<XDocument> Project = new(() => XDocument.Load(LooseXaml.SourceFile("Views", "ProjectView.xaml")));
    private static readonly Lazy<XDocument> AllProjects = new(() => XDocument.Load(LooseXaml.SourceFile("Views", "KanbanView.xaml")));

    private static XElement Named(XDocument document, string name) =>
        document.Descendants().Single(element => (string?)element.Attribute(Xaml + "Name") == name);

    private static int Place(XDocument document, string name) => document.Descendants().ToList().IndexOf(Named(document, name));

    [Test]
    public void TheToolbar_ThenTheProjectTabs_ThenTheFilters_ThenTheViewsOwnChoices()
    {
        int[] places = [.. new[] { "MainToolBar", "ProjectTabStrip", "SearchBar", "BoardShowBar", "BoardSurface", "ProjectPane", "AllProjectsPane" }
            .Select(name => Place(Window.Value, name))];

        Assert.That(places, Is.Ordered);
    }

    [Test]
    public void TheFilters_AreTheSameInEveryView()
    {
        XElement bar = Named(Window.Value, "SearchBar");

        Assert.That(bar.AncestorsAndSelf().Select(element => (string?)element.Attribute("Visibility")), Is.All.Null, "never hidden with the view");
        Assert.That(bar.Descendants().Select(element => (string?)element.Attribute(Xaml + "Name")), Is.SupersetOf(new[]
        {
            "SearchBox", "TagsToggle", "WorkedOnChoice", "ActiveOnlyToggle", "HideRestToggle", "ClearSearch",
        }));
    }

    [Test]
    public void WorkedOn_WrapsWithItsLabel()
    {
        XElement choice = Named(Window.Value, "WorkedOnChoice");

        Assert.That(choice.Parent, Is.Not.SameAs(Named(Window.Value, "SearchBar")));
        Assert.That(choice.Parent!.Elements(Presentation + "TextBlock").Select(label => (string?)label.Attribute("Text")), Is.EqualTo(new[] { "Worked on:" }));
    }

    [Test]
    public void TheToolbarAndTheFilters_EachHaveARowOfTheirOwn()
    {
        XElement filters = Named(Window.Value, "SearchBar");
        XElement tray = Named(Window.Value, "MainToolBar").Parent!;

        Assert.That(tray.Parent, Is.SameAs(filters.Parent));
        Assert.That(new[] { tray, filters }.Select(row => (string?)row.Attribute("DockPanel.Dock")), Is.All.EqualTo("Top"));
    }

    [Test]
    public void InAProject_TheViewSwitchAndTheStateChips_AreAboveTheSummary()
    {
        Assert.That(new[] { "GroupBy", "Counts", "Where", "Split" }.Select(name => Place(Project.Value, name)), Is.Ordered);
    }

    [Test]
    public void OnAllProjects_ItsChoices_AreAtTheTop()
    {
        Assert.That(Place(AllProjects.Value, "FilterBar"), Is.LessThan(Place(AllProjects.Value, "ColumnHeaders")));
    }

    [Test]
    public void NoHeader_HoldsACommand()
    {
        IEnumerable<string?> onTheirButtons = Named(Project.Value, "Toolbar").Descendants(Presentation + "Button").Select(button => (string?)button.Attribute(Xaml + "Name"));

        Assert.That(onTheirButtons, Is.EqualTo(new[] { "ChipButton" }), "a state chip filters");
        Assert.That(Project.Value.Descendants().Attributes("Command").Select(command => command.Value), Has.None.EqualTo("{Binding OpenWhatNeedsAttentionCommand}"));
        Assert.That(Named(Window.Value, "BoardShowBar").Descendants(Presentation + "Button"), Is.Empty);
        Assert.That(Named(AllProjects.Value, "FilterBar").Descendants(Presentation + "Button").Select(button => (string?)button.Attribute("Command")), Is.Empty,
            "the card sizes are choices, drawn as a selector");
    }
}
