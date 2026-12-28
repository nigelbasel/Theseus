using Theseus.Model.Board;

namespace Theseus.Model.Links;

/// <summary>
/// The board's one filter as the Chains tree reads it: a card stays only where the board shows it undimmed, so the
/// projects and workstreams the filter leaves out are not listed.
/// </summary>
/// <param name="Filter">The board's filter.</param>
/// <param name="Card">Reads a card the way the board filters it, by key; null for a card the board does not have.</param>
public sealed record ChainBoardFilter(CardFilter Filter, Func<string, FilterableCard?> Card)
{
    public static ChainBoardFilter None { get; } = new(CardFilter.None, _ => null);

    public bool Narrows => Filter.IsOn || Filter.HidesAnything;

    public bool Keeps(SearchableCard card)
    {
        ArgumentNullException.ThrowIfNull(card);

        if (!Narrows)
        {
            return true;
        }

        FilterableCard filterable = Card(card.Key) ?? new FilterableCard(card, IsLive: false, WaitsOnOwner: false, SinceLastSession: null);

        return Filter.Showing(filterable) == CardShowing.Shown;
    }
}
