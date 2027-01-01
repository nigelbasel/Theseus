using System.Xml.Linq;
using Theseus.Tests.Conventions;

namespace Theseus.Tests.Windows;

/// <summary>
/// A command appears in one place per view: Focus lead on the toolbar and the Project menu, the overview report under the
/// toolbar's More, a board card with one main button and More, a card's Properties without the card's own buttons, and a
/// proposal decided only in its own window.
/// </summary>
[TestFixture]
public class OnePlacePerViewTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly Lazy<XDocument> Window = new(() => XDocument.Load(LooseXaml.SourceFile("MainWindow.xaml")));
    private static readonly Lazy<XDocument> ProjectView = new(() => XDocument.Load(LooseXaml.SourceFile("Views", "ProjectView.xaml")));

    private static IEnumerable<string?> Commands(XElement scope) =>
        scope.Descendants().Select(element => (string?)element.Attribute("Command")).Where(command => command is not null);

    private static XElement Named(XDocument document, string name) =>
        document.Descendants().Single(element => (string?)element.Attribute(Xaml + "Name") == name);

    [Test]
    public void TheProjectsHeader_HasNoFocusLead_StartOrOverviewButtons()
    {
        Assert.That(Commands(ProjectView.Value.Root!), Has.None.AnyOf(
            "{Binding FocusLeadCommand}", "{Binding MakeOverviewCommand}", "{Binding AskOverviewProseCommand}"));
    }

    [Test]
    public void LetItRun_ShowsOnlyOnAStoppedProject()
    {
        Assert.That((string?)Named(ProjectView.Value, "StandingLine").Attribute("Visibility"),
            Is.EqualTo("{Binding IsHeld, Converter={StaticResource Visible}}"));
    }

    [Test]
    public void TheToolbarsMore_HoldsTheOverviewReport()
    {
        XElement more = Named(Window.Value, "ProjectMoreTool");

        Assert.That(Commands(more), Is.SupersetOf(new[] { "{Binding ProjectMenu.MakeOverview}", "{Binding ProjectMenu.AskOverviewProse}" }));
    }

    [Test]
    public void ABoardCard_HasStartOrFocus_AndMore_AndNoOtherButton()
    {
        XElement card = Window.Value.Descendants(Presentation + "DataTemplate").Single(template => (string?)template.Attribute(Xaml + "Key") == "CardTemplate");
        XElement row = Named(Window.Value, "CardRunState").Parent!;

        Assert.That(row.Elements(Presentation + "Button").Select(button => (string?)button.Attribute("AutomationProperties.Name")),
            Is.EqualTo(new[] { "{Binding PrimaryAction}", "Focus", "More" }));
        Assert.That(card.Descendants().Contains(row), Is.True);
    }

    [Test]
    public void TheCardMenu_HasStopPauseAndArchive_ForTheButtonsTheCardDropped()
    {
        XElement menu = Window.Value.Descendants(Presentation + "ContextMenu").Single(each => (string?)each.Attribute(Xaml + "Key") == "CardMenu");

        Assert.That(Commands(menu), Is.SupersetOf(new[] { "{Binding StopCommand}", "{Binding MenuPauseCommand}", "{Binding ArchiveCommand}" }));
    }

    [Test]
    public void TheToolbar_HasPause_BesideStopAndArchive()
    {
        XElement toolbar = Window.Value.Descendants(Presentation + "ToolBar").First();

        Assert.That(Commands(toolbar), Is.SupersetOf(new[] { "{Binding PieceCards.Stop}", "{Binding PieceCards.Pause}", "{Binding PieceCards.Archive}" }));
    }

    [Test]
    public void APropertiesOverview_HasNoStartStopFocusOrSpawn_AndSpawnIsOnLinksOnly()
    {
        XElement overview = Window.Value.Descendants(Presentation + "TabItem").Single(tab => (string?)tab.Attribute("Header") == "Overview"
            && tab.Descendants().Any(element => (string?)element.Attribute(Xaml + "Name") == "DrawerRunState"));

        Assert.Multiple(() =>
        {
            Assert.That(Commands(overview), Has.None.AnyOf("{Binding StartCardCommand}", "{Binding StopCardCommand}",
                "{Binding FocusCardCommand}", "{Binding SpawnFollowOnCommand}"));
            Assert.That(Window.Value.Descendants(Presentation + "Button").Count(button => (string?)button.Attribute("Command") == "{Binding SpawnFollowOnCommand}"),
                Is.EqualTo(1), "on the Links tab");
        });
    }

    [Test]
    public void ASelectedPiecesActions_AreOnTheMainToolbar_NotInItsBox()
    {
        XElement toolbar = Window.Value.Descendants(Presentation + "ToolBar").First();

        Assert.Multiple(() =>
        {
            Assert.That(Named(Window.Value, "CardActionsTool").Descendants(Presentation + "ContextMenu").Single().Attribute("ItemsSource")?.Value, Is.EqualTo("{Binding ProjectView.Properties.ToolbarActions}"));
            Assert.That(toolbar.Descendants().Contains(Named(Window.Value, "CardActionsTool")), Is.True);
            Assert.That(ProjectView.Value.Descendants(Presentation + "ItemsControl").Where(list => (string?)list.Attribute("ItemsSource") == "{Binding Actions}")
                .Select(list => (string?)list.Attribute(Xaml + "Name")), Is.EqualTo(new[] { "ActionNotes" }));
        });
    }

    [Test]
    public void APieceOfWorksBox_OpensItsCardsMenu_OnARightClick_AndItsProperties_OnADoubleClick()
    {
        XElement box = Named(ProjectView.Value, "Box");

        Assert.That((box.Attribute("ContextMenuOpening")?.Value, box.Attribute("MouseLeftButtonDown")?.Value), Is.EqualTo(("OnBoxMenuOpening", "OnBoxMouseDown")));
    }

    [Test]
    public void AProposal_IsRejectedOnlyInItsOwnWindow()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Commands(Window.Value.Root!), Has.None.EqualTo("{Binding AskRejectCommand}"));
            Assert.That(Commands(ProjectView.Value.Root!), Has.None.EqualTo("{Binding AskRejectCommand}"));
        });
    }
}
