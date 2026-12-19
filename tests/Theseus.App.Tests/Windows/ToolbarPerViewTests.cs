using System.Xml.Linq;
using Theseus.Tests.Conventions;

namespace Theseus.Tests.Windows;

/// <summary>
/// What the main toolbar holds in each view, read from its markup: the board's commands for the selected cards, and a
/// project's commands with the selected piece's actions; All projects is a project view whose project commands are greyed.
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
    public void OnTheBoard_TheSelectedCardsCommands_AndNoProjectsOnes()
    {
        List<string> shown = [.. ShownOn("board")];

        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.SupersetOf(new[]
            {
                "{Binding StartSelectedCommand}", "{Binding StopSelectedCommand}", "{Binding ChosenCard.Pause}", "{Binding ArchiveSelectedCommand}",
            }));
            Assert.That(shown, Has.None.AnyOf("{Binding ProjectStartCommand}", "{Binding ProjectFocusLeadCommand}", "SelectedPieceActions"));
        });
    }

    [Test]
    public void InAProject_ItsCommands_AndTheSelectedPiecesActions_AndNoCardSelectionOnes()
    {
        List<string> shown = [.. ShownOn("project")];

        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.SupersetOf(new[]
            {
                "{Binding ProjectStartCommand}", "{Binding ProjectStopCommand}", "{Binding ProjectFocusLeadCommand}", "SelectedPieceActions",
                "ProjectMoreTool", "{Binding ViewMenu.FoldAll}", "{Binding ViewMenu.UnfoldAll}",
            }));
            Assert.That(shown, Has.None.AnyOf("{Binding StartSelectedCommand}", "{Binding ChosenCard.Pause}", "{Binding ArchiveSelectedCommand}"));
        });
    }

    [TestCase("{Binding PieceCards.Start}", "Start card")]
    [TestCase("{Binding PieceCards.Stop}", "Stop card")]
    [TestCase("{Binding ProjectStartCommand}", "Start project")]
    [TestCase("{Binding ProjectStopCommand}", "Stop project")]
    public void InAProject_StartAndStop_SayWhetherTheyActOnTheCardOrTheProject(string command, string name)
    {
        XElement button = Toolbar.Value.Elements(Presentation + "Button").Single(each => (string?)each.Attribute("Command") == command);

        Assert.That((string?)button.Attribute("AutomationProperties.Name"), Is.EqualTo(name));
        Assert.That(button.Descendants(Presentation + "TextBlock").Select(text => ((string?)text.Attribute("Text"))?.TrimEnd('…')), Is.EqualTo(new[] { name }));
        Assert.That((string?)button.Attribute("Visibility"), Does.Contain("IsProjectViewShown"));
    }
}
