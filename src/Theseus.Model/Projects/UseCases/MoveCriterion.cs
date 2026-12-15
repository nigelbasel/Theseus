namespace Theseus.Model.Projects.UseCases;

/// <summary>
/// Moves a criterion to the end of another objective's criteria. Its tick, Evidence and Waiting lines go with it; the
/// objective it goes to must not have it already.
/// </summary>
/// <param name="Objective">Its objective, by number.</param>
/// <param name="Index">Its place there, from 0.</param>
/// <param name="Text">Its text as the caller saw it.</param>
/// <param name="Into">The objective it goes to, by number.</param>
public sealed record MoveCriterion(string Objective, int Index, string Text, string Into) : IPlanReshaping
{
    /// <inheritdoc/>
    public ProjectDecision<PlanReshape> Decide(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);

        ShownPlan plan = new(project);
        (Objective? source, Criterion? moved, ProjectRefusal? refusal) = plan.Criterion(Objective, Index, Text);

        if (refusal is not null)
        {
            return new ProjectDecision<PlanReshape>(refusal);
        }

        if (plan.Objective(Into) is not { Found: { } to })
        {
            return new ProjectDecision<PlanReshape>(new ProjectRefusal(ProjectRefusalKind.NoSuchObjective) { Objective = Into });
        }

        if (to.Id == source!.Id)
        {
            return new ProjectDecision<PlanReshape>(new ProjectRefusal(ProjectRefusalKind.SamePlace) { Objective = Into });
        }

        if (to.Criteria.Any(each => each.Text == moved!.Text))
        {
            return new ProjectDecision<PlanReshape>(new ProjectRefusal(ProjectRefusalKind.CriterionTwice) { Objective = Into, Text = moved!.Text });
        }

        ReshapedPlan shaped = new(project.State.Sections);
        shaped.Replace(source with { Criteria = [.. source.Criteria.Where(each => each.Id != moved!.Id)] });
        shaped.Replace(to.WithCriteriaAdded([moved!]));
        string met = moved!.IsMet ? ", met, with its evidence," : string.Empty;
        string decision = $"Moved criterion '{moved.Text}'{met} from objective {plan.Named(source)} to objective {plan.Named(to)}";

        return new ProjectDecision<PlanReshape>(new PlanReshape(shaped.Sections, ProjectChangeKind.CriterionMoved, $"{Objective} #{Index + 1}", decision)
        {
            Number = to.Number,
        });
    }
}
