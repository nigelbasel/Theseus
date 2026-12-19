using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Theseus.App;
using Theseus.App.ViewModels;

namespace Theseus.Tests.Windows;

/// <summary>
/// The toolbar's view buttons and the commands that act on what is shown. The board offers All projects, All projects
/// offers Board, and a project offers both; Board and All projects are also in View, with Ctrl+B and Ctrl+0. The board
/// shows the card commands, and a project shows the project's own.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ProjectViewCommandTests
{
    [Test]
    public void OnTheBoard_TheToolbarStartsWithBackForwardBoardAndAllProjects_TheBoardPressed() =>
        MainWindowFixture.Run((window, shell) =>
        {
            Assert.That(Shown(window).Take(4), Is.EqualTo(new[] { "Back", "Forward", "Board", "All projects" }));
            Assert.That(Pressed(window), Is.EqualTo(new[] { "Board" }));

            ((Button)window.FindName("AllProjectsButton")).Command.Execute(null);

            Assert.That(shell.OpenAllProjectsCommand.Runs, Has.Count.EqualTo(1));
        });

    [Test]
    public void OnAllProjects_TheToolbarKeepsBothViews_AllProjectsPressed() =>
        MainWindowFixture.Run((window, shell) =>
        {
            shell.ShowAllProjects(KanbanViewModel.Build([], new Theseus.Tests.ViewModels.MemorySettingsStore(), _ => null, _ => { }, (_, _) => { }), []);
            window.UpdateLayout();

            Assert.That(Shown(window).Take(4), Is.EqualTo(new[] { "Back", "Forward", "Board", "All projects" }));
            Assert.That(Pressed(window), Is.EqualTo(new[] { "All projects" }));

            ((Button)window.FindName("BoardButton")).Command.Execute(null);

            Assert.That(shell.CloseProjectCommand.Runs, Has.Count.EqualTo(1));
        });

    [Test]
    public void InAProject_TheToolbarOffersBoardAndAllProjects() =>
        MainWindowFixture.Run((window, shell) =>
        {
            shell.ShowProjectView();
            window.UpdateLayout();

            Assert.That(Shown(window).Take(4), Is.EqualTo(new[] { "Back", "Forward", "Board", "All projects" }));
            Assert.That(Pressed(window), Is.Empty, "a project's view is neither");
        });

    [Test]
    public void ViewsBoardAndAllProjectsItems_RunTheSameCommands_WithCtrlBAndCtrl0() =>
        MainWindowFixture.Run((window, shell) =>
        {
            MenuItem board = (MenuItem)window.FindName("BoardMenu");
            MenuItem all = (MenuItem)window.FindName("AllProjectsMenu");

            board.Command.Execute(null);
            all.Command.Execute(null);

            Assert.That((board.InputGestureText, all.InputGestureText), Is.EqualTo(("Ctrl+B", "Ctrl+0")));
            Assert.That((shell.CloseProjectCommand.Runs.Count, shell.OpenAllProjectsCommand.Runs.Count), Is.EqualTo((1, 1)));
        });

    [Test]
    public void OnTheBoard_TheCardCommandsShow_AndTheProjectsDoNot() =>
        MainWindowFixture.Run((window, _) =>
        {
            Assert.That(Shown(window), Is.SupersetOf(new[] { "Start selected", "Stop selected", "Archive selected", "Fold cards with no session" }));
            Assert.That(Shown(window), Has.None.EqualTo("Start project").And.None.EqualTo("Stop project").And.None.EqualTo("Start card").And.None.EqualTo("Stop card").And.None.EqualTo("More project commands"));
        });

    [Test]
    public void InAProject_TheProjectsCommandsShow_AndTheCardCommandsDoNot() =>
        MainWindowFixture.Run((window, shell) =>
        {
            shell.ShowProjectView();
            window.UpdateLayout();

            Assert.That(Shown(window), Is.SupersetOf(new[] { "Start project", "Stop project", "Start card", "Stop card", "More project commands", "Fold all", "Unfold all" }));
            Assert.That(Shown(window), Has.None.EqualTo("Start selected").And.None.EqualTo("Stop selected").And.None.EqualTo("Archive selected"));
        });

    [Test]
    public void TheProjectMenu_IsOnTheMenuBar_AfterWorkstream() =>
        MainWindowFixture.Run((window, _) =>
        {
            List<string> top = [.. ((Menu)LogicalTreeHelper.GetChildren(window).OfType<DockPanel>().First().Children.OfType<Menu>().First())
                .Items.OfType<MenuItem>().Select(item => (string)item.Header)];

            Assert.That(top.IndexOf("_Project"), Is.EqualTo(top.IndexOf("_Workstream") + 1));
        });

    [Test]
    public void BackAndForward_RunTheShellsHistoryCommands() =>
        MainWindowFixture.Run((window, shell) =>
        {
            ((Button)window.FindName("GoBackButton")).Command.Execute(null);
            ((Button)window.FindName("GoForwardButton")).Command.Execute(null);

            Assert.That((shell.GoBackCommand.Runs.Count, shell.GoForwardCommand.Runs.Count), Is.EqualTo((1, 1)));
        });

    [Test]
    public void WaitingForYou_IsAToolbarButtonOfItsOwn_InEveryView_AndOpensItsTab() =>
        MainWindowFixture.Run((window, shell) =>
        {
            List<string> onTheBoard = Shown(window);
            shell.ShowProjectView();
            window.UpdateLayout();
            List<string> inAProject = Shown(window);
            ToggleButton waiting = (ToggleButton)window.FindName("WaitingForYouButton");
            waiting.IsChecked = true;

            Assert.Multiple(() =>
            {
                Assert.That(onTheBoard, Does.Contain("Waiting for you"));
                Assert.That(inAProject, Does.Contain("Waiting for you"));
                Assert.That(shell.Chains.IsWaitingTabShown, Is.True);
            });
        });

    private static List<string> Pressed(Window window) =>
        [.. ((ToolBar)window.FindName("MainToolBar")).Items.OfType<Button>()
            .Where(button => AutomationProperties.GetItemStatus(button) == "Shown").Select(AutomationProperties.GetName)];

    private static List<string> Shown(Window window) =>
        [.. ((ToolBar)window.FindName("MainToolBar")).Items.OfType<ButtonBase>()
            .Where(button => button.Visibility == Visibility.Visible).Select(AutomationProperties.GetName)];
}
