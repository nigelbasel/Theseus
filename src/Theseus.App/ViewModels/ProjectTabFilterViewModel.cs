using Theseus.Model.Board;

namespace Theseus.App.ViewModels;

/// <summary>The project tabs as the board's filter leaves them: some hidden, some dimmed, and how many are hidden.</summary>
public sealed class ProjectTabFilterViewModel : ObservableObject
{
    private readonly BoardViewModel _board;
    private IReadOnlyList<ProjectTabViewModel> _shown = [];
    private string _hiddenText = string.Empty;

    public ProjectTabFilterViewModel(BoardViewModel board)
    {
        _board = board;
        _board.Search.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(BoardSearchViewModel.Filter))
            {
                Apply();
            }
        };
    }

    /// <summary>Every open project's tab, hidden or not.</summary>
    public IReadOnlyList<ProjectTabViewModel> All { get; private set; } = [];

    /// <summary>The tabs the strip shows, each with the key that now opens it.</summary>
    public IReadOnlyList<ProjectTabViewModel> Shown
    {
        get => _shown;
        private set => Set(ref _shown, value);
    }

    /// <summary>"2 projects hidden", or empty.</summary>
    public string HiddenText
    {
        get => _hiddenText;
        private set => Set(ref _hiddenText, value);
    }

    /// <summary>Takes a new reading of the tabs.</summary>
    public void Show(IReadOnlyList<ProjectTabViewModel> all)
    {
        All = all;
        Apply();
    }

    private void Apply()
    {
        List<(ProjectTabViewModel Tab, CardShowing Showing)> kept =
            [.. All.Select(tab => (tab, _board.ShowingTab(tab.Name, tab.IsOpen))).Where(each => each.Item2 != CardShowing.Hidden)];
        IReadOnlyList<ProjectTabViewModel> shown =
            [.. kept.Select((each, index) => each.Tab with { IsOutsideFilter = each.Showing == CardShowing.Dimmed, Key = ProjectTabKeys.KeyFor(index, kept.Count) })];
        int hidden = All.Count - kept.Count;

        if (!shown.SequenceEqual(Shown))
        {
            Shown = shown;
        }

        HiddenText = hidden == 0 ? string.Empty : $"{hidden} {(hidden == 1 ? "project" : "projects")} hidden";
    }
}
