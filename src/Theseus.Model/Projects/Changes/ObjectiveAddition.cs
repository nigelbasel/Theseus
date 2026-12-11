namespace Theseus.Model.Projects;

/// <summary>An objective added to a phase, with its criteria and what each waits on.</summary>
/// <param name="Phase">Its phase, by number.</param>
/// <param name="Title">Its title.</param>
/// <param name="Criteria">Its criteria.</param>
/// <param name="Waits">What each criterion waits on, in the same order; shorter than the criteria when the rest wait on nothing.</param>
public sealed record ObjectiveAddition(int Phase, string Title, IReadOnlyList<string> Criteria, IReadOnlyList<CriterionWaiting?> Waits)
{
    /// <summary>Its pipeline; still to be chosen when null.</summary>
    public PipelineKind? Pipeline { get; init; }

    /// <summary>The objective it follows, by number; null for the end of the phase.</summary>
    public string? After { get; init; }

    /// <summary>Its state; the phase's default when null.</summary>
    public PlanState? State { get; init; }

    /// <summary>The number it took.</summary>
    public string Number { get; init; } = string.Empty;

    /// <summary>"4.2 to 4.3, 4.3 to 4.4" for the objectives renumbered to make room for it; empty when none moved.</summary>
    public string Moved { get; init; } = string.Empty;
}
