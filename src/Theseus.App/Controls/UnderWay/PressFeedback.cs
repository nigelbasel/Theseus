using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Theseus.ViewModels.Primitives;

namespace Theseus.App.Controls.UnderWay;

/// <summary>
/// Shows, on the button pressed and on the card it is on, that the work the press started is under way until it has
/// landed. A menu item shows it on what its menu was opened from, since the menu has closed.
/// </summary>
public sealed class PressFeedback
{
    private FrameworkElement? _pressed;
    private bool _isClick;

    /// <summary>Watches every button, menu item, key and mouse press of the app's windows, for as long as the app runs.</summary>
    public void Watch()
    {
        EventManager.RegisterClassHandler(typeof(ButtonBase), ButtonBase.ClickEvent, new RoutedEventHandler(Clicked), handledEventsToo: true);
        EventManager.RegisterClassHandler(typeof(MenuItem), MenuItem.ClickEvent, new RoutedEventHandler(Clicked), handledEventsToo: true);
        EventManager.RegisterClassHandler(typeof(Window), Keyboard.PreviewKeyDownEvent, new KeyEventHandler(KeyPressed), handledEventsToo: true);
        EventManager.RegisterClassHandler(typeof(Window), Mouse.PreviewMouseDownEvent, new MouseButtonEventHandler(MousePressed), handledEventsToo: true);
        EventManager.RegisterClassHandler(typeof(Window), Mouse.PreviewMouseUpEvent, new MouseButtonEventHandler(MousePressed), handledEventsToo: true);
        CommandPress.Pressed += Show;
    }

    private void Clicked(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(sender, e.OriginalSource) && sender is FrameworkElement element)
        {
            Remember(element, isClick: true);
        }
    }

    // These act on what has the focus; every other shortcut is the window's, and shows on no card.
    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Return or Key.Space or Key.Delete && e.OriginalSource is FrameworkElement element)
        {
            Remember(element);
        }
    }

    private void MousePressed(object sender, MouseButtonEventArgs e)
    {
        DependencyObject? at = e.OriginalSource as DependencyObject;

        while (at is FrameworkContentElement text)
        {
            at = text.Parent;
        }

        if (at is FrameworkElement element)
        {
            Remember(element);
        }
    }

    // The command runs within the dispatch its click or key is raised in, and an operation at Send is the next to run.
    private void Remember(FrameworkElement element, bool isClick = false)
    {
        _pressed = element;
        _isClick = isClick;
        element.Dispatcher.BeginInvoke(DispatcherPriority.Send, () => _pressed = null);
    }

    private void Show(CommandPress press)
    {
        if (_pressed is { } element && element.CheckAccess())
        {
            _pressed = null;
            _ = new PressMarks(press, new PressedPlace(element, _isClick));
        }
    }
}
