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

    /// <summary>The choice's words with an access key on their last word: "Last _week".</summary>
    public string Header
    {
        get
        {
            int last = Choice.Label.LastIndexOf(' ') + 1;

            return Choice.Label[..last] + "_" + Choice.Label[last..];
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
