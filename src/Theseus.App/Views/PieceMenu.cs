using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Theseus.App.ViewModels;

namespace Theseus.App.Views;

/// <summary>
/// A piece of work's right-click menu, made as it is asked for by right-click, Shift+F10 or the Menu key: it says what is so
/// then, and a page of boxes carries no built menus.
/// </summary>
/// <param name="box">The box or card it is the menu of.</param>
internal sealed class PieceMenu(FrameworkElement box)
{
    /// <summary>Whether what was right-clicked in the box has a menu of its own, as a stage and selectable text do.</summary>
    public bool IsOfAPart(DependencyObject? clicked)
    {
        for (DependencyObject? at = clicked; at is not null && !ReferenceEquals(at, box); at = ParentOf(at))
        {
            if (at is TextBoxBase or FrameworkElement { ContextMenu: not null })
            {
                return true;
            }
        }

        return false;
    }

    // A run of text is no visual: its parent is found by the logical tree.
    private static DependencyObject? ParentOf(DependencyObject at) => at is Visual ? VisualTreeHelper.GetParent(at) : LogicalTreeHelper.GetParent(at);

    /// <summary>Opens it at the pointer, or under the box when a key asked for it.</summary>
    public void Open(IReadOnlyList<MenuEntryViewModel> entries, Style item, ContextMenuEventArgs e)
    {
        e.Handled = true;

        ContextMenu menu = new ContextMenu
        {
            ItemsSource = entries,
            ItemContainerStyle = item,
            FontFamily = SystemFonts.MessageFontFamily,
            PlacementTarget = box,
            Placement = e.CursorLeft < 0 ? PlacementMode.Bottom : PlacementMode.MousePoint,
        };

        menu.IsOpen = true;
    }
}
