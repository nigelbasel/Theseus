using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Theseus.App.Controls.UnderWay;
using Theseus.App.ViewModels;
using Theseus.Tests.ViewModels;
using Theseus.ViewModels.Primitives;

namespace Theseus.Tests.Windows;

/// <summary>The button and card pressed show that the press's work is under way, once it lasts long enough to notice, until it has landed.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[NonParallelizable]
public class PressFeedbackTests
{
    private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private static readonly Lazy<PressFeedback> Feedback = new(() =>
    {
        PressFeedback feedback = new();
        feedback.Watch();

        return feedback;
    });

    private readonly BusyLineViewModel _line = new();
    private readonly Button _button = new() { Content = "Press" };
    private readonly Border _card = new() { Width = 200, Height = 100 };
    private readonly AdornerDecorator _root = new();
    private BusyScope? _work;
    private Window? _window;

    [SetUp]
    public void SetUp()
    {
        _ = Feedback.Value;
        BoardFixture board = new BoardFixture().With("one");
        board.Board.Refresh();
        _card.DataContext = board.Card("one");
        _card.Child = _button;
        _root.Child = _card;
        _button.Command = new Command(_ => _work = _line.Begin("Working on it…"));
        Draw();
    }

    [TearDown]
    public void TearDown()
    {
        _work?.Dispose();
        _work = null;
        _root.Child = null;
        _card.Child = null;

        if (_window is not null)
        {
            _window.Content = null;
            _window = null;
        }

        _card.ContextMenu = null;
    }

    [Test]
    public void WorkThatLasts_IsShownOnTheButtonAndItsCard_UntilItLands()
    {
        Press(_button);
        Assert.That(() => _work, Is.Not.Null);
        WaitUntil(() => IsMarked(_button));
        (bool card, string status) = (IsMarked(_card), AutomationProperties.GetItemStatus(_button));
        _work!.Dispose();
        WaitUntil(() => !IsMarked(_button));

        Assert.That((card, status, IsMarked(_card), AutomationProperties.GetItemStatus(_button)), Is.EqualTo((true, "Working…", false, string.Empty)));
    }

    [Test]
    public void WorkOverInAMoment_IsNotShown()
    {
        Press(_button);
        _work!.Dispose();
        bool isEverMarked = false;
        long until = Environment.TickCount64 + 700;
        WaitUntil(() => (isEverMarked |= IsMarked(_button) || IsMarked(_card)) || Environment.TickCount64 > until);

        Assert.That(isEverMarked, Is.False);
    }

    [Test]
    public void AMenuItem_ShowsItOnTheCardItsMenuWasOpenedOn()
    {
        MenuItem item = new() { Header = "Do it", Command = _button.Command };
        _card.ContextMenu = new ContextMenu { PlacementTarget = _card, Items = { item } };
        ((IInvokeProvider)new MenuItemAutomationPeer(item).GetPattern(PatternInterface.Invoke)).Invoke();
        WaitUntil(() => _work is not null);
        WaitUntil(() => IsMarked(_card));
        _work!.Dispose();
        WaitUntil(() => !IsMarked(_card));

        Assert.That(IsMarked(_button), Is.False);
    }

    [Test]
    public void AMenuOfSomethingThatIsNoCard_ShowsItThere()
    {
        _card.DataContext = null;
        MenuItem item = new() { Header = "Do it", Command = _button.Command };
        _card.ContextMenu = new ContextMenu { PlacementTarget = _card, Items = { item } };
        ((IInvokeProvider)new MenuItemAutomationPeer(item).GetPattern(PatternInterface.Invoke)).Invoke();
        WaitUntil(() => _work is not null);

        Assert.That(() => WaitUntil(() => IsMarked(_card)), Throws.Nothing);
    }

    [Test]
    public void AWindowsShortcut_ShowsNothingOnTheCardThatHasTheFocus()
    {
        PressKey(Key.F5);
        long until = Environment.TickCount64 + 700;
        WaitUntil(() => Environment.TickCount64 > until);

        Assert.That((IsMarked(_button), IsMarked(_card)), Is.EqualTo((false, false)));
    }

    [Test]
    public void AKeyPressedOnACard_ShowsItOnTheCard()
    {
        PressKey(Key.Return);
        WaitUntil(() => IsMarked(_card));

        Assert.That(IsMarked(_button), Is.False);
    }

    [Test]
    public void AMousePressOnACard_ShowsItOnTheCard()
    {
        InAWindow();
        _card.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseUpEvent });
        _button.Command.Execute(null);

        Assert.That(() => WaitUntil(() => IsMarked(_card)), Throws.Nothing);
    }

    [Test]
    public void ACardDrawnAfreshBeforeItsWorkShows_IsMarkedWhereItIsNow()
    {
        InAWindow();
        Border afresh = new() { Width = 200, Height = 100, DataContext = _card.DataContext };
        _button.Command = new Command(_ =>
        {
            _work = _line.Begin("Working on it…");
            _ = _button.Dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
            {
                _root.Child = afresh;
                Draw();
            });
        });
        Press(_button);
        WaitUntil(() => IsMarked(afresh));
        _work!.Dispose();

        Assert.That(() => WaitUntil(() => !IsMarked(afresh)), Throws.Nothing);
    }

    [Test]
    public void ACommandTheOwnerDidNotPress_IsShownNowhere()
    {
        _button.Command.Execute(null);
        long until = Environment.TickCount64 + 700;
        WaitUntil(() => Environment.TickCount64 > until);

        Assert.That((IsMarked(_button), IsMarked(_card)), Is.EqualTo((false, false)));
    }

    private void Press(Button button)
    {
        ((IInvokeProvider)new ButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke)).Invoke();
        WaitUntil(() => _work is not null);
    }

    private void PressKey(Key key)
    {
        InAWindow();
        using HwndSource source = new(new HwndSourceParameters("keys", 1, 1) { WindowStyle = 0 });
        _button.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        _button.Command.Execute(null);
    }

    private void InAWindow()
    {
        _window = new Window { Content = _root };
        Draw();
    }

    private void Draw()
    {
        _root.Measure(new Size(400, 300));
        _root.Arrange(new Rect(0, 0, 400, 300));
        _root.UpdateLayout();
    }

    private static bool IsMarked(UIElement element) =>
        AdornerLayer.GetAdornerLayer(element)?.GetAdorners(element)?.OfType<UnderWayMark>().Any() == true;

    private static void WaitUntil(Func<bool> isSo)
    {
        long until = Environment.TickCount64 + (long)Patience.TotalMilliseconds;

        while (!isSo())
        {
            Assert.That(Environment.TickCount64, Is.LessThan(until), "it never came");
            DispatcherFrame frame = new();
            DispatcherTimer timer = new(DispatcherPriority.Background) { Interval = Moment };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                frame.Continue = false;
            };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }
    }
}
