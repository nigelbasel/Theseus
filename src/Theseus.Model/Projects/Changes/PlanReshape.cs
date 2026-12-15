namespace Theseus.Model.Projects;

/// <summary>The plan after a change to its shape, and the decision row that records it.</summary>
/// <param name="Sections">The plan's sections after the change.</param>
/// <param name="Kind">What kind of change its history records.</param>
/// <param name="Subject">What its history names: the objective or criterion, by number as it was.</param>
/// <param name="Decision">The decision row, naming the places by title.</param>
public sealed record PlanReshape(IReadOnlyList<PlanSection> Sections, ProjectChangeKind Kind, string Subject, string Decision)
{
    /// <summary>"4.2 to 4.3, 4.3 to 4.4" for the objectives renumbered; empty when none was.</summary>
    public string Renumbered { get; init; } = string.Empty;

    /// <summary>The number the objective changed has after it, when it is still there.</summary>
    public string? Number { get; init; }
}
