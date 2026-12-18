using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Theseus.App;

/// <summary>
/// Asks to choose one of a list, such as the place an objective moves to. Its action stays off until one is chosen, and
/// says why on hover; a double-click chooses at once.
/// </summary>
public partial class ChoiceWindow : Window
{
    private const string NoneReason = "Choose one first.";

    /// <summary>Creates the window.</summary>
    public ChoiceWindow(string title, string label, IReadOnlyList<string> items)
    {
        InitializeComponent();
        Title = title;
        Label.Text = label;
        Items.ItemsSource = items;
        UpdateAction();
        Loaded += (_, _) => Items.Focus();
    }

    /// <summary>Shows it over its owner and gives the place chosen, from 0, or null when cancelled.</summary>
    public int? Ask() => ShowDialog() == true && Items.SelectedIndex >= 0 ? Items.SelectedIndex : null;

    private void OnSelected(object sender, SelectionChangedEventArgs e) => UpdateAction();

    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Items.SelectedIndex >= 0)
        {
            QuestionWindow.Finish(this, true);
        }
    }

    private void UpdateAction()
    {
        OkButton.IsEnabled = Items.SelectedIndex >= 0;
        OkButton.ToolTip = OkButton.IsEnabled ? null : NoneReason;
    }

    private void OnOk(object sender, RoutedEventArgs e) => QuestionWindow.Finish(this, true);
}
