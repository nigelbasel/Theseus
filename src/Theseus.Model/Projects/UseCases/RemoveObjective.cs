namespace Theseus.Model.Projects.UseCases;

/// <summary>
/// Removes an empty objective: one with no cards and no criteria. The objectives after it in its phase move up one, with
/// their references.
/// </summary>
/// <param name="Objective">The objective, by number.</param>
/// <param name="Title">Its title as the caller saw it.</param>
/// <param name="Why">Why it goes, in one line; null for no reason.</param>
public sealed record RemoveObjective(string Objective, string Title, string? Why = null) : IPlanReshaping
{
    /// <inheritdoc/>
    public ProjectDecision<PlanReshape> Decide(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);

        ShownPlan plan = new(project);
        (Objective? removed, ProjectRefusal? refusal) = plan.Objective(Objective, Title);

        if (refusal is not null)
        {
            return new ProjectDecision<PlanReshape>(refusal);
        }

        if (removed!.Members.Count > 0)
        {
            return new ProjectDecision<PlanReshape>(new ProjectRefusal(ProjectRefusalKind.HasCards) { Objective = Objective });
        }

        if (removed.Criteria.Count > 0)
        {
            return new ProjectDecision<PlanReshape>(new ProjectRefusal(ProjectRefusalKind.HasCriteria) { Objective = Objective });
        }

        string named = plan.Named(removed);
        ReshapedPlan shaped = new(project.State.Sections);
        shaped.Take(removed);
        string why = string.IsNullOrWhiteSpace(Why) ? string.Empty : $": {Why.Trim()}";
        string decision = $"Removed the empty objective {named}{why}{plan.Renumbered(shaped)}";

        return new ProjectDecision<PlanReshape>(new PlanReshape(shaped.Sections, ProjectChangeKind.ObjectiveRemoved, Objective, decision)
        {
            Renumbered = shaped.Renumbered,
        });
    }
}
