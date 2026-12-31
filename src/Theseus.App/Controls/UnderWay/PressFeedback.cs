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

    /// <summary>Watches every button, menu item and key press of the app's windows, for as long as the app runs.</summary>
    public void Watch()
    {
        EventManager.RegisterClassHandler(typeof(ButtonBase), ButtonBase.ClickEvent, new RoutedEventHandler(Clicked), handledEventsToo: true);
        EventManager.RegisterClassHandler(typeof(MenuItem), MenuItem.ClickEvent, new RoutedEventHandler(Clicked), handledEventsToo: true);
        EventManager.RegisterClassHandler(typeof(Window), Keyboard.PreviewKeyDownEvent, new KeyEventHandler(KeyPressed), handledEventsToo: true);
        CommandPress.Pressed += Show;
    }

    private void Clicked(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(sender, e.OriginalSource) && sender is FrameworkElement element)
        {
            Remember(element);
        }
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement element)
        {
            Remember(element);
        }
    }

    // The command runs within the dispatch its click or key is raised in, and an operation at Send is the next to run.
    private void Remember(FrameworkElement element)
    {
        _pressed = element;
        element.Dispatcher.BeginInvoke(DispatcherPriority.Send, () => _pressed = null);
    }

    private void Show(CommandPress press)
    {
        if (_pressed is { } element && element.CheckAccess())
        {
            _pressed = null;
            _ = new PressMarks(press, new PressedPlace(element));
        }
    }
}
