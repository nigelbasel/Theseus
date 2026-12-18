using Theseus.Model.Board;

namespace Theseus.App.ViewModels;

/// <summary>One choice of Edit › Worked on: ticked while it is the one the filter uses.</summary>
public sealed class WorkedOnChoiceViewModel : ObservableObject
{
    private readonly Func<WorkedOn> _chosen;
    private readonly Action<WorkedOn> _choose;

    public WorkedOnChoiceViewModel(WorkedOn choice, Func<WorkedOn> chosen, Action<WorkedOn> choose)
    {
        Choice = choice;
        _chosen = chosen;
        _choose = choose;
    }

    public WorkedOn Choice { get; }

    /// <summary>The choice's words with an access key on the second: "Last _week", "Last _3 days".</summary>
    public string Header
    {
        get
        {
            int second = Choice.Label.IndexOf(' ') + 1;

            return Choice.Label[..second] + "_" + Choice.Label[second..];
        }
    }

    public bool IsChecked
    {
        get => _chosen() == Choice;
        set
        {
            if (value)
            {
                _choose(Choice);
            }

            Raise(nameof(IsChecked));
        }
    }

    internal void ShowChosen() => Raise(nameof(IsChecked));
}
