namespace Theseus.Model.Projects;

/// <summary>The rounds of requirements.</summary>
/// <param name="All">Every round, in order.</param>
public sealed record Rounds(IReadOnlyList<PlanRound> All) : PlanSection
{
    /// <summary>Prose under the rounds, word for word.</summary>
    public string After { get; init; } = string.Empty;
}
