using System.Windows;
using System.Windows.Automation;
using System.Windows.Documents;
using System.Windows.Threading;
using Theseus.ViewModels.Primitives;

namespace Theseus.App.Controls.UnderWay;

/// <summary>Marks one press's button and card from when its work has lasted long enough to notice until the work has landed.</summary>
internal sealed class PressMarks
{
    /// <summary>As long as the busy line waits, so quick work flickers neither.</summary>
    public static readonly TimeSpan Noticed = TimeSpan.FromSeconds(0.4);

    /// <summary>What a screen reader hears of a button whose work is under way.</summary>
    public const string Status = "Working…";

    private readonly CommandPress _press;
    private readonly PressedPlace _place;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _wait;
    private readonly DependencyObject? _contents;
    private UnderWayMark? _onButton;
    private UnderWayMark? _onCard;
    private FrameworkElement? _card;

    public PressMarks(CommandPress press, PressedPlace place)
    {
        _press = press;
        _place = place;
        _dispatcher = Dispatcher.CurrentDispatcher;
        _wait = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher) { Interval = Noticed };
        _wait.Tick += (_, _) => Mark();
        _contents = (place.Button ?? place.CardElement) is { } element ? Window.GetWindow(element)?.Content as DependencyObject : null;
        press.Changed += () => _dispatcher.BeginInvoke(Follow);
    }

    // Null where nothing can be drawn over it, as when it is no longer shown.
    private static UnderWayMark? MarkOn(FrameworkElement pressed) => AdornerLayer.GetAdornerLayer(pressed) is { } layer ? new UnderWayMark(pressed, layer) : null;

    private void Follow()
    {
        if (_press.IsUnderWay)
        {
            _wait.Start();

            return;
        }

        _wait.Stop();
        _onButton?.Remove();
        _onButton = null;
        _place.Button?.ClearValue(AutomationProperties.ItemStatusProperty);

        LeaveCard();
    }

    private void LeaveCard()
    {
        if (_card is not null)
        {
            _card.Unloaded -= DrawnAfresh;
            _card = null;
        }

        _onCard?.Remove();
        _onCard = null;
    }

    private void Mark()
    {
        _wait.Stop();

        if (_place.Button is { } button)
        {
            _onButton ??= MarkOn(button);
            button.SetValue(AutomationProperties.ItemStatusProperty, Status);
        }

        if (_onCard is null && _place.CardElement is { } card)
        {
            MarkCard(card);
        }
    }

    // A card that moves to another cell is drawn by another element, perhaps before its work has lasted long enough to show.
    private void MarkCard(FrameworkElement drawn)
    {
        LeaveCard();
        _card = AdornerLayer.GetAdornerLayer(drawn) is null && _contents is not null ? _place.CardUnder(_contents) : drawn;

        if (_card is not null)
        {
            _onCard = MarkOn(_card);
            _card.Unloaded += DrawnAfresh;
        }
    }

    private void DrawnAfresh(object sender, RoutedEventArgs e) => _dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
    {
        if (_press.IsUnderWay && _contents is not null && _place.CardUnder(_contents) is { } drawn)
        {
            MarkCard(drawn);
        }
    });
}
