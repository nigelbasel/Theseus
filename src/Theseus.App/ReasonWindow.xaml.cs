using System.Windows;
using System.Windows.Controls;
using Theseus.App.ViewModels;

namespace Theseus.App;

/// <summary>Asks for the user's reason in a box with room for several paragraphs, that grows with the window. The words are given back exactly as typed.</summary>
public partial class ReasonWindow : Window
{
    /// <summary>Creates the window for one decision.</summary>
    public ReasonWindow(ReasonAsked asked)
    {
        ArgumentNullException.ThrowIfNull(asked);

        InitializeComponent();
        Title = asked.Title;
        QuestionText.Text = asked.Question;
        ActionButton.Content = asked.Action;
        Update();
        Loaded += (_, _) => ReasonBox.Focus();
    }

    /// <summary>The reason given, or null when none was.</summary>
    public string? Reason { get; private set; }

    /// <summary>Shows it over its owner and gives the reason, or null when cancelled.</summary>
    public string? Ask()
    {
        ShowDialog();

        return Reason;
    }

    private void OnChanged(object sender, TextChangedEventArgs e) => Update();

    private void Update()
    {
        ActionButton.IsEnabled = !string.IsNullOrWhiteSpace(ReasonBox.Text);
        ActionButton.ToolTip = ActionButton.IsEnabled ? null : "Type your reason first.";
    }

    private void OnAction(object sender, RoutedEventArgs e)
    {
        Reason = ReasonBox.Text;
        QuestionWindow.Finish(this, true);
    }
}
