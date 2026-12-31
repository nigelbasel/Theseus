using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Theseus.App.ViewModels;

namespace Theseus.App.Controls;

/// <summary>The user's notes on the document beside it. A note just added is ready to be typed in.</summary>
public partial class PassageNotesPane : UserControl
{
    /// <summary>Creates the pane.</summary>
    public PassageNotesPane()
    {
        InitializeComponent();
        DataContextChanged += (_, change) =>
        {
            if (change.OldValue is PassageNotesViewModel before)
            {
                before.Added -= TypeIn;
            }

            if (change.NewValue is PassageNotesViewModel now)
            {
                now.Added += TypeIn;
            }
        };
    }

    private void TypeIn(PassageNoteViewModel note) => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
    {
        if (UnsentList.ItemContainerGenerator.ContainerFromItem(note) is FrameworkElement row)
        {
            row.BringIntoView();
            row.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
    });

    private void OnTyped(object sender, KeyboardFocusChangedEventArgs e) => (DataContext as PassageNotesViewModel)?.Keep();
}
