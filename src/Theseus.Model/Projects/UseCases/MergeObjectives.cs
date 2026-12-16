namespace Theseus.Model.Projects.UseCases;

/// <summary>
/// Merges an objective with no cards into another. Its criteria go to the end of the other's, with their ticks, Evidence and
/// Waiting lines; one the other has already, word for word, is folded into it. Its prose goes under the other's, its
/// place closes up, and references to its number follow the objective it went into.
/// </summary>
/// <param name="Objective">The objective that goes, by number.</param>
/// <param name="Title">Its title as the caller saw it.</param>
/// <param name="Into">The objective it goes into, by number.</param>
/// <param name="IntoTitle">That one's title as the caller saw it.</param>
public sealed record MergeObjectives(string Objective, string Title, string Into, string IntoTitle) : IPlanReshaping
{
    /// <inheritdoc/>
    public ProjectDecision<PlanReshape> Decide(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);

        ShownPlan plan = new(project);
        if (!plan.TryObjective(Objective, Title, out Objective? gone, out ProjectRefusal? refusal))
        {
            return new ProjectDecision<PlanReshape>(refusal);
        }

        if (!plan.TryObjective(Into, IntoTitle, out Objective? kept, out ProjectRefusal? intoRefusal))
        {
            return new ProjectDecision<PlanReshape>(intoRefusal);
        }

        if (gone.Id == kept.Id)
        {
            return new ProjectDecision<PlanReshape>(new ProjectRefusal(ProjectRefusalKind.SamePlace) { Objective = Into });
        }

        if (gone.Members.Count > 0)
        {
            return new ProjectDecision<PlanReshape>(new ProjectRefusal(ProjectRefusalKind.HasCards) { Objective = Objective });
        }

        string named = plan.Named(gone);
        string into = plan.Named(kept);
        ReshapedPlan shaped = new(project.State.Sections);
        shaped.Replace(Merged(gone, kept));
        shaped.Take(gone);
        shaped.Merged(gone, kept);
        string criteria = gone.Criteria.Count switch
        {
            0 => string.Empty,
            1 => ", with its criterion",
            _ => $", with its {gone.Criteria.Count} criteria",
        };
        string decision = $"Merged objective {named} into {into}{criteria}{plan.Renumbered(shaped)}";

        return new ProjectDecision<PlanReshape>(new PlanReshape(shaped.Sections, ProjectChangeKind.ObjectivesMerged, Objective, decision));
    }

    private static Objective Merged(Objective gone, Objective kept)
    {
        List<Criterion> criteria = [.. kept.Criteria];
        List<Criterion> added = [];

        foreach (Criterion criterion in gone.Criteria)
        {
            int same = criteria.FindIndex(each => each.Text == criterion.Text);

            if (same < 0)
            {
                added.Add(criterion);
            }
            else
            {
                criteria[same] = criteria[same].Absorbing(criterion);
            }
        }

        string prose = string.Join("\n\n", new[] { kept.Outro, gone.IntroWithoutPlaceholder, gone.Outro }.Where(each => each.Trim().Length > 0));

        return (kept with { Criteria = criteria, Outro = prose }).WithCriteriaAdded(added);
    }
}
