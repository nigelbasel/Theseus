namespace Theseus.Model.Projects;

public sealed record Rounds(IReadOnlyList<PlanRound> All) : PlanSection
{
    /// <summary>Prose under the rounds, word for word.</summary>
    public string After { get; init; } = string.Empty;

    /// <inheritdoc />
    public override PlanSection Renumbered(ObjectiveMoves moves)
    {
        ArgumentNullException.ThrowIfNull(moves);

        return this with { All = [.. All.Select(round => round with { Name = moves.In(round.Name), Why = moves.In(round.Why), By = moves.In(round.By) })] };
    }
}
