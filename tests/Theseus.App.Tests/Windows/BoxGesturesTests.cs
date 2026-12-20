using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Theseus.App.ViewModels;
using Theseus.App.Views;
using Theseus.Tests.Projects;
using Theseus.Tests.Selection;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Windows;

/// <summary>What the mouse and the Menu key do on a piece of work's box in a project's view.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[NonParallelizable]
public class BoxGesturesTests
{
    private TestProjectsFolder _folder = null!;
    private ProjectViewModel _view = null!;
    private ProjectView _control = null!;
    private Window _window = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = TestProjectsFolder.Create();
        _view = new ProjectViews(_folder).Theseus();
        _control = new ProjectView { DataContext = _view };
        _window = new Window
        {
            Content = _control, Width = 1400, Height = 3000, Left = -30000, Top = 0, ShowActivated = false, ShowInTaskbar = false,
            WindowStyle = WindowStyle.None,
        };
        _window.Show();
        _window.UpdateLayout();
    }

    [TearDown]
    public void TearDown()
    {
        _window.Close();
        _folder.Dispose();
    }

    private Border[] Boxes => [.. PaneSelectionTests.Descendants<Border>(_control).Where(border => border is { Name: "Box", DataContext: PieceNodeViewModel, IsVisible: true })];

    private static PieceNodeViewModel NodeOf(Border box) => (PieceNodeViewModel)box.DataContext;

    [Test]
    public void ARightClick_SelectsTheBox_AndOpensItsMenu()
    {
        Border box = Boxes[1];
        _view.Select(NodeOf(Boxes[0]));

        ContextMenuEventArgs asked = Ask(box, left: 5);

        Assert.That(asked.Handled, Is.True);
        Assert.That(_view.Selection, Is.SameAs(NodeOf(box)));
    }

    [Test]
    public void TheMenuKey_AfterAClick_OpensTheSelectedBoxsMenu_AlsoWithAStageSelected()
    {
        Assert.That(Ask(_control, left: -1).Handled, Is.False, "nothing is selected");

        PieceNodeViewModel node = NodeOf(Boxes[1]);
        _view.Select(node);
        Assert.That(Ask(_control, left: -1).Handled, Is.True);

        _view.Select(node.Stages[0]);
        Assert.That(Ask(_control, left: -1).Handled, Is.True, "Start card acts on this card too");
    }

    [Test]
    public void ARightClick_OnTheEmptyPage_OpensNoBoxsMenu()
    {
        _view.Select(NodeOf(Boxes[1]));

        Assert.That(Ask(_control, left: 5).Handled, Is.False);
    }

    private static ContextMenuEventArgs Ask(FrameworkElement on, double left)
    {
        ContextMenuEventArgs asked = (ContextMenuEventArgs)Activator.CreateInstance(typeof(ContextMenuEventArgs),
            BindingFlags.Instance | BindingFlags.NonPublic, null, [on, true, left, left], null)!;
        on.RaiseEvent(asked);

        return asked;
    }
}
