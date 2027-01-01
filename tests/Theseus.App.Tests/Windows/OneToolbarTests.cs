using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Theseus.App;
using Theseus.App.Controls;
using Theseus.App.ViewModels;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Windows;

/// <summary>
/// There is one toolbar, the same in every view: the same buttons in the same order with the same words. One that does not
/// apply is greyed and says why, and none is hidden. The least used are at the right, so they leave a narrow window first.
/// </summary>
[TestFixture]
[NonParallelizable]
public class OneToolbarTests
{
    private static readonly string[] Everything =
    [
        "Back", "Forward", "Board", "All projects",
        "New workstream", "New project",
        "Start card", "Stop card", "Pause card", "Archive card", "Focus session", "Card actions",
        "Start project", "Stop project", "Focus lead session", "What needs attention", "More project commands",
        "Live sessions panel", "Locks panel", "Chains panel", "Waiting for you",
        "Fold cards with no session", "Fold all", "Unfold all", "Reset columns",
        "Time", "Morning standup", "Arrange windows",
        "Refresh",
    ];

    [Test]
    public void OnTheBoard_ItHoldsEveryCommand() => MainWindowFixture.Run((window, _) => Assert.That(Shown(window), Is.EqualTo(Everything)));

    [Test]
    public void InAProject_ItHoldsTheSame() =>
        MainWindowFixture.Run((window, shell) =>
        {
            shell.ShowProjectView();
            window.UpdateLayout();

            Assert.That(Shown(window), Is.EqualTo(Everything));
        });

    [Test]
    public void OnAllProjects_ItHoldsTheSame() =>
        MainWindowFixture.Run((window, shell) =>
        {
            ShowAllProjects(window, shell);

            Assert.That(Shown(window), Is.EqualTo(Everything));
        });

    [Test]
    public void ItsWords_AreTheSameInEveryView() =>
        MainWindowFixture.Run((window, shell) =>
        {
            List<string> onTheBoard = Words(window);
            shell.ShowProjectView();
            window.UpdateLayout();
            List<string> inAProject = Words(window);
            ShowAllProjects(window, shell);

            Assert.That(onTheBoard, Is.EqualTo(new[]
            {
                "Board", "All projects", "New", "Start card", "Stop card", "Pause card", "Archive card", "Card actions ▾", "Start project", "Stop project…",
            }));
            Assert.That(inAProject, Is.EqualTo(onTheBoard));
            Assert.That(Words(window), Is.EqualTo(onTheBoard));
        });

    [Test]
    public void EveryGreyedButton_SaysWhy_OnHover() =>
        MainWindowFixture.Run((window, shell) =>
        {
            AssertGreyedAndSaysWhy(window, "More project commands");
            ShowAllProjects(window, shell);
            AssertGreyedAndSaysWhy(window, "Start card", "Card actions", "More project commands", "Fold cards with no session");
        });

    [Test]
    public void InANarrowWindow_TheRightHandEndLeavesFirst() =>
        MainWindowFixture.Run((window, _) =>
        {
            ToolBar bar = Bar(window);
            List<FrameworkElement> items = [.. bar.Items.OfType<FrameworkElement>()];
            List<bool> gone = [.. items.Select(ToolBar.GetIsOverflowItem)];

            Assert.That(bar.HasOverflowItems, Is.True);
            Assert.That(gone.SkipWhile(each => !each), Is.All.True, "once one has gone, so has everything to its right");
            Assert.That(items.Select(ToolBar.GetOverflowMode), Is.All.EqualTo(OverflowMode.AsNeeded));
        }, size: new Size(900, 760));

    [Test]
    public void WhatNeedsAttention_IsASmallIcon32High_NamedForWhatItDoes() =>
        MainWindowFixture.Run((window, shell) =>
        {
            shell.ShowProjectView();
            window.UpdateLayout();
            Button button = Bar(window).Items.OfType<Button>().Single(each => AutomationProperties.GetName(each) == "What needs attention");

            Assert.That(button.ActualHeight, Is.EqualTo(32).Within(0.5));
            Assert.That(button.ActualWidth, Is.LessThanOrEqualTo(button.ActualHeight + 20), "a small icon, not a word");
            Assert.That((string)button.Tag, Does.StartWith("What needs attention"), "its hover says what it does");
            Assert.That(button.Focusable && KeyboardNavigation.GetIsTabStop(button), Is.True, "reached with the keyboard");
        }, size: new Size(2400, 760));

    private static void ShowAllProjects(Window window, FakeShell shell)
    {
        shell.ShowAllProjects(KanbanViewModel.Build([], new MemorySettingsStore(), _ => null, _ => { }, (_, _) => { }), []);
        window.UpdateLayout();
    }

    private static void AssertGreyedAndSaysWhy(Window window, params string[] expected)
    {
        List<Button> off = [.. Bar(window).Items.OfType<Button>().Where(button => !button.IsEnabled)];

        Assert.That(off.Select(AutomationProperties.GetName), Is.SupersetOf(expected));
        Assert.Multiple(() =>
        {
            foreach (Button button in off)
            {
                Assert.That(OffReason.GetText(button), Is.Not.Null.And.Not.Empty, AutomationProperties.GetName(button));
                Assert.That(button.ToolTip, Is.EqualTo(OffReason.GetText(button)), AutomationProperties.GetName(button));
                Assert.That(ToolTipService.GetShowOnDisabled(button), Is.True, AutomationProperties.GetName(button));
            }
        });
    }

    private static ToolBar Bar(Window window) => (ToolBar)window.FindName("MainToolBar");

    private static List<string> Shown(Window window) =>
        [.. Bar(window).Items.OfType<ButtonBase>().Where(button => button.Visibility == Visibility.Visible).Select(AutomationProperties.GetName)];

    private static List<string> Words(Window window) =>
        [.. Bar(window).Items.OfType<Button>().Select(button => button.Content).OfType<StackPanel>()
            .SelectMany(panel => panel.Children.OfType<TextBlock>()).Where(text => text is not GlyphText).Select(text => text.Text)];
}
