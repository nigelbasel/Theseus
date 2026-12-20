namespace Theseus.Model.Projects;

/// <summary>The plan after a change to its shape, and the decision row that records it.</summary>
/// <param name="Sections">The plan's sections after the change.</param>
/// <param name="Kind">What kind of change its history records.</param>
/// <param name="Subject">What its history names: the objective or criterion, by number as it was.</param>
/// <param name="Decision">The decision row, naming the places by title.</param>
public sealed record PlanReshape(IReadOnlyList<PlanSection> Sections, ProjectChangeKind Kind, string Subject, string Decision);
