using Theseus.Model.Board;
using Theseus.Model.Domain;

namespace Theseus.App.ViewModels;

/// <summary>Works the board's one filter out, away from the window's thread when the filter changes.</summary>
public sealed class BoardFiltering
{
    private readonly BoardViewModel _board;

    internal BoardFiltering(BoardViewModel board)
    {
        _board = board;
        Shown = new BoardFilterReading(CardFilter.None, new Dictionary<WorkstreamCardViewModel, FilterableCard>(),
            new Dictionary<ProjectCardViewModel, FilterableProject>());
    }

    /// <summary>Runs a reading away from the window's thread. Set by the app; unset, a reading runs in place.</summary>
    public Func<BusyScope, Func<Action>, Task<Action>> ReadOffThread { get; set; } = (_, read) => Task.FromResult(read());

    public Func<DateTimeOffset> Now { get; set; } = () => DateTimeOffset.UtcNow;

    /// <summary>Says on the busy line what the board works out away from the window's thread. Set by the app.</summary>
    public Func<string, BusyScope> Busy { get; set; } = _ => BusyScope.Unshown;

    /// <summary>When a card's last session was known to be open, archived cards included. Set by the app on each refresh.</summary>
    public Func<string, DateTimeOffset?> LastOpen { get; set; } = _ => null;

    internal BoardFilterReading Shown { get; set; }

    public CardShowing ShowingTab(string project, bool isOpen) => Shown.ShowingTab(project, isOpen);

    public FilterableCard Filterable(WorkstreamCardViewModel card)
    {
        ArgumentNullException.ThrowIfNull(card);

        return new FilterableCard(card.Searchable, card.IsLive, !card.WaitsHeld && _board.WaitsOnOwner?.Invoke(card.Key) == true,
            SinceLastSession(card.Key));
    }

    internal FilterableCard Filterable(Workstream archived) =>
        new(new SearchableCard(archived.Key, archived.Title, archived.Project ?? string.Empty, archived.Area ?? string.Empty, archived.JiraKeys,
                archived.Tags, [], []), IsLive: false, WaitsOnOwner: false,
            SinceLastSession: SinceLastSession(archived.Key));

    internal async void OnFilterChanged(Action onceShown)
    {
        if (_board.Filter.Equals(Shown.Filter))
        {
            return;
        }

        _board.ForgetCurrentMatch();
        Func<BoardFilterReading> read = Reading();
        Action land;

        using (BusyScope shown = Busy("Filtering the board…"))
        {
            land = await ReadOffThread(shown, () =>
            {
                BoardFilterReading reading = read();

                return () => Land(reading, onceShown);
            });
        }

        land();
    }

    // A filter changed again since is another reading's to show, and a refresh may have placed this one already.
    private void Land(BoardFilterReading reading, Action onceShown)
    {
        if (!reading.Filter.Equals(_board.Filter))
        {
            return;
        }

        if (!reading.Filter.Equals(Shown.Filter))
        {
            _board.Place(reading);
        }

        onceShown();
    }

    /// <summary>Gathers what the filter reads of everything on the board, and returns what works the filter out from it.</summary>
    internal Func<BoardFilterReading> Reading()
    {
        CardFilter filter = _board.Filter;

        if (!filter.IsOn && !filter.HidesAnything)
        {
            return () => Unfiltered(filter);
        }

        Dictionary<WorkstreamCardViewModel, FilterableCard> cards = _board.Cards.ToDictionary(card => card, Filterable);
        Dictionary<string, FilterableCard> byKey = new(StringComparer.OrdinalIgnoreCase);

        foreach ((WorkstreamCardViewModel card, FilterableCard facts) in cards)
        {
            byKey.TryAdd(card.Key, facts);
        }

        ILookup<string, string> claimed = _board.ClaimedByProjects();
        Dictionary<ProjectCardViewModel, FilterableProject> projects = _board.ProjectCards.ToDictionary(project => project, project => new FilterableProject(
            new FilterableCard(SearchableOf(project), project.IsLive, !project.ShowsStanding && project.WaitingCount > 0, null),
            [.. _board.KeysIn(project, claimed).Select(key => byKey.GetValueOrDefault(key)).OfType<FilterableCard>()]));

        return () => new BoardFilterReading(filter, cards, projects);
    }

    internal void HideEmptyPlaces()
    {
        bool hides = Shown.Filter.HidesEmptyPlaces;

        foreach (BoardRowViewModel row in _board.Rows)
        {
            row.IsShown = !hides || row.HasCards;
        }

        foreach (StageHeaderViewModel header in _board.StageHeaders)
        {
            header.IsShown = !hides || header.HasCards;
        }
    }

    private TimeSpan? SinceLastSession(string key) => LastOpen(key) is { } last ? Now() - last : null;

    private static BoardFilterReading Unfiltered(CardFilter filter) =>
        new(filter, new Dictionary<WorkstreamCardViewModel, FilterableCard>(), new Dictionary<ProjectCardViewModel, FilterableProject>());

    private static SearchableCard SearchableOf(ProjectCardViewModel project) =>
        new(project.Name, project.Title, string.Empty, string.Empty, [], project.Tags, [], []);
}
