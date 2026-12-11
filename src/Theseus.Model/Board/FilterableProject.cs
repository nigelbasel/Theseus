namespace Theseus.Model.Board;

/// <summary>What the filter reads of a project: its own card, and the cards in it.</summary>
public sealed record FilterableProject(FilterableCard Own, IReadOnlyList<FilterableCard> Cards)
{
    public bool IsActive => Own.IsActive || Cards.Any(card => card.IsActive);

    /// <summary>Its own card, worked on whenever any card in it was.</summary>
    public FilterableCard AsOneCard => Own with { SinceLastSession = Cards.Append(Own).Min(card => card.SinceWorkedOn) };
}
