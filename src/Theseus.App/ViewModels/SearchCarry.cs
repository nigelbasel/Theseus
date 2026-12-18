using Theseus.Model.Board;

namespace Theseus.App.ViewModels;

/// <summary>
/// What the board's filter says of a project view's boxes. A box is read by its card, by the checks of it, and by its
/// title when it has no card on the board. A verifier has no box of its own, so a filter that matched only verifiers would
/// otherwise light the project and then highlight nothing in it.
/// </summary>
public sealed class SearchCarry
{
    private readonly CardFilter _filter;
    private readonly Func<string, FilterableCard?> _card;

    /// <summary>Creates it; <paramref name="card"/> reads a board card by key, or null when the board has no such card.</summary>
    public SearchCarry(CardFilter filter, Func<string, FilterableCard?> card)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(card);

        _filter = filter;
        _card = card;
    }

    /// <summary>Which boxes are highlighted; null when nothing is searched for.</summary>
    public Func<PieceNodeViewModel, bool>? Highlights => _filter.IsOn ? node => _filter.Admits(Read(node)) : null;

    /// <summary>Which boxes are hidden; null when the filter hides nothing.</summary>
    public Func<PieceNodeViewModel, bool>? Hides => _filter.HidesAnything ? node => _filter.Showing(Read(node)) == CardShowing.Hidden : null;

    private FilterableProject Read(PieceNodeViewModel node)
    {
        FilterableCard own = (node.Piece.Card is { } card ? _card(card.Key) : null)
            ?? new FilterableCard(new SearchableCard(node.Name, node.Title, string.Empty, string.Empty, [], [], [], []),
                IsLive: false, WaitsOnOwner: false, SinceLastSession: null);

        return new FilterableProject(own, [.. node.Piece.CheckCards.Select(check => _card(check.Key)).OfType<FilterableCard>()]);
    }
}
