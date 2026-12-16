namespace Theseus.Model.Projects.UseCases;

/// <summary>
/// Merges a criterion into another that says the same, in the same objective or another: the first goes, and the one
/// kept keeps its words, and takes the first's tick and evidence when it is not met and the first is.
/// </summary>
/// <param name="Objective">The objective of the criterion that goes, by number.</param>
/// <param name="Index">Its place there, from 0.</param>
/// <param name="Text">Its text as the caller saw it.</param>
/// <param name="Into">The objective of the criterion kept, by number.</param>
/// <param name="IntoIndex">Its place there, from 0.</param>
/// <param name="IntoText">Its text as the caller saw it.</param>
public sealed record MergeCriterion(string Objective, int Index, string Text, string Into, int IntoIndex, string IntoText) : IPlanReshaping
{
    /// <inheritdoc/>
    public ProjectDecision<PlanReshape> Decide(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);

        ShownPlan plan = new(project);
        if (!plan.TryCriterion(Objective, Index, Text, out Objective? source, out Criterion? gone, out ProjectRefusal? refusal))
        {
            return new ProjectDecision<PlanReshape>(refusal);
        }

        if (!plan.TryCriterion(Into, IntoIndex, IntoText, out Objective? to, out Criterion? kept, out ProjectRefusal? intoRefusal))
        {
            return new ProjectDecision<PlanReshape>(intoRefusal);
        }

        if (gone.Id == kept.Id)
        {
            return new ProjectDecision<PlanReshape>(new ProjectRefusal(ProjectRefusalKind.SamePlace) { Objective = Into });
        }

        ReshapedPlan shaped = new(project.State.Sections);
        shaped.Replace(source with { Criteria = [.. source.Criteria.Where(each => each.Id != gone.Id)] });
        Objective target = shaped.In(plan.PhaseOf(to).Number).First(each => each.Id == to.Id);
        shaped.Replace(target with { Criteria = [.. target.Criteria.Select(each => each.Id == kept.Id ? each.Absorbing(gone) : each)] });
        string decision = $"Merged criterion '{gone.Text}' of objective {plan.Named(source)} into criterion '{kept.Text}' of objective {plan.Named(to)}";

        return new ProjectDecision<PlanReshape>(new PlanReshape(shaped.Sections, ProjectChangeKind.CriteriaMerged, $"{Objective} #{Index + 1}", decision));
    }
}
