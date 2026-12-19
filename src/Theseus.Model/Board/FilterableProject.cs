namespace Theseus.Model.Board;

public sealed record FilterableProject(FilterableCard Own, IReadOnlyList<FilterableCard> Cards)
{
    public bool IsActive => Own.IsActive || Cards.Any(card => card.IsActive);

    /// <summary>Its own card, worked on whenever any card in it was.</summary>
    public FilterableCard AsOneCard => Own with { SinceLastSession = Cards.Append(Own).Min(card => card.SinceWorkedOn) };
}
