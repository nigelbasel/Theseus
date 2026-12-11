using Theseus.Model.Board;

namespace Theseus.App.ViewModels;

/// <summary>What the filter says of everything on the board. Made of facts gathered beforehand, so it can be made on any thread.</summary>
internal sealed class BoardFilterReading
{
    private readonly HashSet<IBoardCard> _matching = [];
    private readonly HashSet<IBoardCard> _hiddenBySearch = [];
    private readonly HashSet<IBoardCard> _hiddenByActiveOnly = [];
    private readonly Dictionary<string, FilterableProject> _projects = new(StringComparer.OrdinalIgnoreCase);

    public BoardFilterReading(CardFilter filter, IReadOnlyDictionary<WorkstreamCardViewModel, FilterableCard> cards,
        IReadOnlyDictionary<ProjectCardViewModel, FilterableProject> projects)
    {
        Filter = filter;
        CardFilter search = filter with { ActiveOnly = false };
        CardFilter activeOnly = filter with { HideRest = false };

        foreach ((WorkstreamCardViewModel card, FilterableCard facts) in cards)
        {
            Note(card, filter.Admits(facts), search.Showing(facts), activeOnly.Showing(facts));
        }

        foreach ((ProjectCardViewModel project, FilterableProject facts) in projects)
        {
            Note(project, filter.Admits(facts), search.Showing(facts), activeOnly.Showing(facts));
            _projects[project.Name] = facts;
        }
    }

    public CardFilter Filter { get; }

    public bool IsMatch(IBoardCard item) => !Filter.IsOn || _matching.Contains(item);

    public bool IsFound(IBoardCard item) => Filter.IsOn && _matching.Contains(item);

    public bool HiddenBySearch(IBoardCard item) => _hiddenBySearch.Contains(item);

    public bool HiddenByActiveOnly(IBoardCard item) => _hiddenByActiveOnly.Contains(item);

    public bool Hides(IBoardCard item) => HiddenBySearch(item) || HiddenByActiveOnly(item);

    public CardShowing ShowingTab(string project, bool isOpen) =>
        _projects.TryGetValue(project, out FilterableProject? facts) ? Filter.ShowingTab(facts, isOpen) : CardShowing.Shown;

    private void Note(IBoardCard item, bool matches, CardShowing bySearch, CardShowing byActiveOnly)
    {
        if (matches)
        {
            _matching.Add(item);
        }

        if (bySearch == CardShowing.Hidden)
        {
            _hiddenBySearch.Add(item);
        }

        if (byActiveOnly == CardShowing.Hidden)
        {
            _hiddenByActiveOnly.Add(item);
        }
    }
}
