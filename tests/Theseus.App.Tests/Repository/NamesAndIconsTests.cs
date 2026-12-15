using System.Xml.Linq;
using Theseus.Tests.Conventions;

namespace Theseus.Tests.Repository;

/// <summary>
/// One word and one icon for one thing: Fold and Unfold wherever a panel or view folds, the fold-idle command with an
/// icon of its own, "…" on every project command that asks first, a View item named for what it shows, and ✕ to close
/// every side pane.
/// </summary>
[TestFixture]
public class NamesAndIconsTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private const string Close = "";

    private static readonly Lazy<XDocument> Window = new(() => XDocument.Load(LooseXaml.SourceFile("MainWindow.xaml")));

    private static XDocument TabStrip() => XDocument.Load(LooseXaml.SourceFile("Views", "ProjectTabStrip.xaml"));

    private static IEnumerable<string> Names(XDocument document) =>
        document.Descendants().Attributes().Where(attribute => attribute.Name.LocalName == "AutomationProperties.Name").Select(attribute => attribute.Value);

    private static IEnumerable<string> Headers(XDocument document) =>
        document.Descendants(Presentation + "MenuItem").Select(item => (string?)item.Attribute("Header")).OfType<string>();

    private static XElement Named(string name) =>
        Window.Value.Descendants().Single(element => (string?)element.Attribute(Xaml + "Name") == name);

    [Test]
    public void NothingIsCalledCollapseAllOrExpandAll_ExceptTheCardSizes()
    {
        Assert.That(Names(Window.Value), Has.None.EqualTo("Collapse all").And.None.EqualTo("Expand all"));
        Assert.That(((string?)Named("LocksFoldAll").Attribute("AutomationProperties.Name"), (string?)Named("LocksUnfoldAll").Attribute("AutomationProperties.Name")),
            Is.EqualTo(("Fold all", "Unfold all")));
    }

    [Test]
    public void FoldingCardsWithNoSession_HasAnIconOfItsOwn()
    {
        List<XElement> tools = [.. Window.Value.Descendants(Presentation + "ToolBar").Single().Elements(Presentation + "Button")];
        string? idle = tools.Single(button => (string?)button.Attribute("AutomationProperties.Name") == "Fold cards with no session").Attribute("Content")?.Value;
        string? all = tools.Single(button => (string?)button.Attribute("AutomationProperties.Name") == "Fold all").Attribute("Content")?.Value;

        Assert.That(idle, Is.Not.EqualTo(all));
    }

    [Test]
    public void EveryProjectCommandThatAsksFirst_EndsWithAnEllipsis_Everywhere()
    {
        string[] asking = ["S_top the project", "_Close project", "_Archive project"];
        IEnumerable<string> headers = Headers(Window.Value).Concat(Headers(TabStrip()));

        Assert.That(headers.Where(header => asking.Any(command => header.StartsWith(command, StringComparison.Ordinal))),
            Is.Not.Empty.And.All.EndsWith("…"));
    }

    [Test]
    public void TheViewMenusArchiveItem_SaysItShowsArchivedCards()
    {
        XElement view = Window.Value.Descendants(Presentation + "Menu").Single().Elements(Presentation + "MenuItem")
            .Single(item => (string?)item.Attribute("Header") == "_View");

        Assert.That(view.Elements(Presentation + "MenuItem").Select(item => (string?)item.Attribute("Header")),
            Does.Contain("Show _archived cards").And.No.Member("_Archive"));
    }

    [Test]
    public void EverySidePane_ClosesWithAnX()
    {
        string[] closers = ["Hide live sessions", "Hide chains", "Hide locks", "Close Properties"];
        List<XElement> buttons = [.. Window.Value.Descendants(Presentation + "Button")
            .Where(button => closers.Contains((string?)button.Attribute("AutomationProperties.Name")))];

        Assert.That(buttons.Select(button => (string?)button.Attribute("AutomationProperties.Name")), Is.SupersetOf(closers));
        Assert.That(buttons.Select(button => (string?)button.Attribute("Content")), Is.All.EqualTo(Close));
    }
}
