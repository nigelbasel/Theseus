using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Theseus.App.ViewModels;

namespace Theseus.App.Controls.UnderWay;

/// <summary>Where a press was made.</summary>
internal sealed class PressedPlace
{
    private readonly object? _card;

    public PressedPlace(FrameworkElement pressed, bool isClick)
    {
        FrameworkElement? on = pressed is MenuItem item ? OpenedFrom(item) : pressed;
        (_card, CardElement) = CardOf(on);
        Button = (isClick && on is ButtonBase or MenuItem) || (pressed is MenuItem && _card is null) ? on : null;
    }

    /// <summary>The button, or what is no card whose menu was used; null when a card, a key or a card's own menu was.</summary>
    public FrameworkElement? Button { get; }

    /// <summary>What draws the card, project or piece of work pressed on; null when there is none.</summary>
    public FrameworkElement? CardElement { get; }

    /// <summary>What draws the card under <paramref name="root"/> once a refresh has drawn it afresh; null when nothing does.</summary>
    public FrameworkElement? CardUnder(DependencyObject root) => _card is null ? null : Drawing(_card, root);

    private static FrameworkElement? Drawing(object card, DependencyObject root)
    {
        if (root is FrameworkElement element && element is not ContentPresenter && ReferenceEquals(element.DataContext, card))
        {
            return element;
        }

        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            if (Drawing(card, VisualTreeHelper.GetChild(root, index)) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static FrameworkElement? OpenedFrom(MenuItem item)
    {
        FrameworkElement top = item;

        while (ItemsControl.ItemsControlFromItemContainer(top) is { } owner)
        {
            if (owner is not MenuItem)
            {
                return owner is ContextMenu menu ? menu.PlacementTarget as FrameworkElement : top;
            }

            top = owner;
        }

        return top;
    }

    private static (object? Card, FrameworkElement? Element) CardOf(FrameworkElement? from)
    {
        object? card = null;
        FrameworkElement? drawn = null;

        for (DependencyObject? at = from; at is not null; at = Parent(at))
        {
            if (at is not FrameworkElement element)
            {
                continue;
            }

            if (card is null && element.DataContext is WorkstreamCardViewModel or ProjectCardViewModel or PieceNodeViewModel or KanbanCardViewModel)
            {
                card = element.DataContext;
            }

            if (card is not null && element is not ContentPresenter && ReferenceEquals(element.DataContext, card))
            {
                drawn = element;
            }
        }

        return (card, drawn);
    }

    private static DependencyObject? Parent(DependencyObject at) =>
        (at is Visual ? VisualTreeHelper.GetParent(at) : null) ?? LogicalTreeHelper.GetParent(at);
}
