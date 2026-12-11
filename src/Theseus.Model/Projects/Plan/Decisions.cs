namespace Theseus.Model.Projects;

/// <summary>The decisions made on the project.</summary>
/// <param name="All">Every decision, in order.</param>
public sealed record Decisions(IReadOnlyList<Decision> All) : PlanSection
{
    /// <summary>Prose above the decisions, word for word.</summary>
    public string Before { get; init; } = string.Empty;

    /// <summary>Prose under the decisions, word for word.</summary>
    public string After { get; init; } = string.Empty;
}
