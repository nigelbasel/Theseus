using System.Reflection;
using System.Windows.Controls;
using System.Windows.Input;
using Theseus.App.Controls.Selection;
using Theseus.App.Services;

namespace Theseus.Tests.Selection;

[TestFixture]
[Apartment(ApartmentState.STA)]
public class SelectionErrorTests
{
    private static bool IsSelecting(TestDelegate fails) => new UnhandledError(Assert.Catch(fails)!).IsInSelectingText;

    [Test]
    public void AnErrorInAPanesSelection_IsOne()
    {
        Assert.That(IsSelecting(() => PaneSelection.SetIsPane(null!, true)), Is.True);
    }

    [Test]
    public void AnErrorInsideWhatThePaneCallsToSelect_IsOne()
    {
        TextBlock text = new() { Text = "Words" };

        Assert.That(IsSelecting(() => new TextBlockPiece(text).DrawnIn(null!, 0, 3).ToList()), Is.True);
    }

    [TestCase("TextEditorMouse", "MoveFocusToUiScope", true)]
    [TestCase("TextEditorSelection", "_ClearSuggestedX", true)]
    [TestCase("TextEditorTyping", "_FlushPendingInputItems", false)]
    public void AnErrorInATextBoxOfWpfs_IsOneOnlyWhereItSelects(string type, string method, bool isSelecting)
    {
        MethodInfo fails = typeof(TextBox).Assembly.GetType($"System.Windows.Documents.{type}", throwOnError: true)!
            .GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)!;

        Assert.That(IsSelecting(() => fails.Invoke(null, [null])), Is.EqualTo(isSelecting));
    }

    [Test]
    public void AnErrorInWhatACommandDoes_IsNot()
    {
        Assert.That(IsSelecting(() => throw new InvalidOperationException("a command failed")), Is.False);
    }

    [Test]
    public void AnErrorInACommandThePaneRuns_IsNot()
    {
        StackPanel pane = new();
        TextBlock heading = new() { Text = "Heading" };
        heading.InputBindings.Add(new MouseBinding(new FailingCommand(), new MouseGesture(MouseAction.LeftClick)));
        pane.Children.Add(heading);
        PaneSelection.SetIsPane(pane, true);

        Assert.That(IsSelecting(() =>
        {
            heading.RaiseEvent(Left(Mouse.PreviewMouseDownEvent));
            heading.RaiseEvent(Left(Mouse.PreviewMouseUpEvent));
        }), Is.False);
    }

    private static MouseButtonEventArgs Left(System.Windows.RoutedEvent routed) =>
        new(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = routed };

    private sealed class FailingCommand : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => throw new InvalidOperationException("a command failed");
    }
}
