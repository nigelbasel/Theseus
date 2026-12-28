using Theseus.Model.Board;

namespace Theseus.Model.Links;

/// <summary>
/// The board's one filter as the Chains tree reads it: a card stays only where the board shows it undimmed, so the
/// projects and workstreams the filter leaves out are not listed. A project's own tags count as its cards' tags, as they
/// do for the project's box and tab.
/// </summary>
/// <param name="Filter">The board's filter.</param>
/// <param name="Card">Reads a card the way the board filters it, by key; null for a card the board does not have.</param>
/// <param name="ProjectTags">The tags on a project's own card, by project name.</param>
public sealed record ChainBoardFilter(CardFilter Filter, Func<string, FilterableCard?> Card, Func<string, IReadOnlyList<string>> ProjectTags)
{
    public static ChainBoardFilter None { get; } = new(CardFilter.None, _ => null, _ => []);

    public bool Narrows => Filter.IsOn || Filter.HidesAnything;

    public bool Keeps(SearchableCard card)
    {
        ArgumentNullException.ThrowIfNull(card);

        if (!Narrows)
        {
            return true;
        }

        FilterableCard filterable = Card(card.Key) ?? new FilterableCard(card, IsLive: false, WaitsOnOwner: false, SinceLastSession: null);
        IReadOnlyList<string> projectTags = card.Project.Length == 0 ? [] : ProjectTags(card.Project);
        FilterableCard withProjectTags = projectTags.Count == 0
            ? filterable
            : filterable with { Text = filterable.Text with { Tags = [.. filterable.Text.Tags.Union(projectTags, StringComparer.Ordinal)] } };

        return Filter.Showing(withProjectTags) == CardShowing.Shown;
    }
}
