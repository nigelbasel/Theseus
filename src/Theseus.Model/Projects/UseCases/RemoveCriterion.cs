namespace Theseus.Model.Projects.UseCases;

/// <summary>Removes a criterion from its objective, saying why in the decision row when a reason is given.</summary>
/// <param name="Objective">Its objective, by number.</param>
/// <param name="Index">Its place there, from 0.</param>
/// <param name="Text">Its text as the caller saw it.</param>
/// <param name="Why">Why it goes, in one line; null for no reason.</param>
public sealed record RemoveCriterion(string Objective, int Index, string Text, string? Why = null) : IPlanReshaping
{
    /// <inheritdoc/>
    public ProjectDecision<PlanReshape> Decide(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);

        ShownPlan plan = new(project);
        (Objective? source, Criterion? removed, ProjectRefusal? refusal) = plan.Criterion(Objective, Index, Text);

        if (refusal is not null)
        {
            return new ProjectDecision<PlanReshape>(refusal);
        }

        ReshapedPlan shaped = new(project.State.Sections);
        shaped.Replace(source! with { Criteria = [.. source.Criteria.Where(each => each.Id != removed!.Id)] });
        string why = string.IsNullOrWhiteSpace(Why) ? string.Empty : $": {Why.Trim()}";
        string decision = $"Removed criterion '{removed!.Text}' from objective {plan.Named(source)}{why}";

        return new ProjectDecision<PlanReshape>(new PlanReshape(shaped.Sections, ProjectChangeKind.CriterionRemoved, $"{Objective} #{Index + 1}", decision)
        {
            Number = source.Number,
        });
    }
}
