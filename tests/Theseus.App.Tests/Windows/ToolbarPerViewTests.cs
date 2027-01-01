using System.Xml.Linq;
using Theseus.Tests.Conventions;

namespace Theseus.Tests.Windows;

/// <summary>
/// What the main toolbar holds in each view, read from its markup: the commands for the selected cards and for the project,
/// in every view alike.
/// </summary>
[TestFixture]
public class ToolbarPerViewTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly Lazy<XElement> Toolbar = new(() =>
        XDocument.Load(LooseXaml.SourceFile("MainWindow.xaml")).Descendants(Presentation + "ToolBar").First());

    // Each control directly on the toolbar, by its command or name, with the view flag its visibility follows, if any.
    private static IEnumerable<(string What, string? ShownWhen)> Controls() =>
        Toolbar.Value.Elements()
            .Where(element => element.Name.LocalName is "Button" or "ToggleButton" or "ItemsControl")
            .Select(element => (
                (string?)element.Attribute("Command") ?? (string?)element.Attribute(Xaml + "Name") ?? (string?)element.Attribute("AutomationProperties.Name") ?? element.Name.LocalName,
                ((string?)element.Attribute("Visibility")) switch
                {
                    { } binding when binding.Contains("IsBoardShown", StringComparison.Ordinal) => "board",
                    { } binding when binding.Contains("IsProjectViewShown", StringComparison.Ordinal) => "project",
                    _ => null,
                }));

    private static IEnumerable<string> ShownOn(string view) =>
        Controls().Where(control => control.ShownWhen is null || control.ShownWhen == view).Select(control => control.What);

    [Test]
    public void BackForwardBoardAndAllProjects_LeadTheToolbar_InEveryView()
    {
        foreach (string view in new[] { "board", "project" })
        {
            Assert.That(ShownOn(view).Take(4), Is.EqualTo(new[]
            {
                "{Binding GoBackCommand}", "{Binding GoForwardCommand}", "{Binding CloseProjectCommand}", "{Binding OpenAllProjectsCommand}",
            }), view);
        }
    }

    [Test]
    public void OnTheBoard_TheSelectedCardsCommands_AndTheProjectsOnes()
    {
        List<string> shown = [.. ShownOn("board")];

        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.SupersetOf(new[]
            {
                "{Binding PieceCards.Start}", "{Binding PieceCards.Stop}", "{Binding PieceCards.Pause}", "{Binding PieceCards.Archive}",
            }));
            Assert.That(shown, Is.SupersetOf(new[] { "{Binding ProjectStartCommand}", "{Binding ProjectFocusLeadCommand}", "CardActionsTool" }));
        });
    }

    [Test]
    public void InAProject_ItsCommands_AndTheSelectedPiecesActions_AndTheCardOnes()
    {
        List<string> shown = [.. ShownOn("project")];

        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.SupersetOf(new[]
            {
                "{Binding ProjectStartCommand}", "{Binding ProjectStopCommand}", "{Binding ProjectFocusLeadCommand}", "CardActionsTool",
                "ProjectMoreTool", "{Binding ViewMenu.FoldAll}", "{Binding ViewMenu.UnfoldAll}",
            }));
            Assert.That(shown, Is.EqualTo(ShownOn("board")));
        });
    }

    [TestCase("{Binding PieceCards.Start}", "Start card")]
    [TestCase("{Binding PieceCards.Stop}", "Stop card")]
    [TestCase("{Binding ProjectStartCommand}", "Start project")]
    [TestCase("{Binding ProjectStopCommand}", "Stop project")]
    public void StartAndStop_SayWhetherTheyActOnTheCardOrTheProject(string command, string name)
    {
        XElement button = Toolbar.Value.Elements(Presentation + "Button").Single(each => (string?)each.Attribute("Command") == command);

        Assert.That((string?)button.Attribute("AutomationProperties.Name"), Is.EqualTo(name));
        Assert.That(button.Descendants(Presentation + "TextBlock").Select(text => ((string?)text.Attribute("Text"))?.TrimEnd('…')), Is.EqualTo(new[] { name }));
        Assert.That(button.Attribute("Visibility"), Is.Null, "shown in every view");
    }
}
