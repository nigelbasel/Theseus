namespace Theseus.Model.Projects;

/// <summary>
/// A change to the plan's shape: an objective or a criterion moved, merged or removed. The board and the tools make each
/// through <see cref="Project.Reshape"/>, which applies it and records its decision row.
/// </summary>
public interface IPlanReshaping
{
    /// <summary>The plan as it would be after the change, or why the project would not make it.</summary>
    ProjectDecision<PlanReshape> Decide(Project project);
}
