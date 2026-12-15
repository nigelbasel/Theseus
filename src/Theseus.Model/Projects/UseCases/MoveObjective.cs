namespace Theseus.Model.Projects.UseCases;

/// <summary>
/// Moves an objective to another place: first in a phase, after one of its objectives, or at its end. The objectives after
/// the place it left move up one, those after the place it takes move down one, and every number Theseus writes in
/// Waiting, Evidence and Rounds lines follows its objective. Its criteria, ticks and cards go with it.
/// </summary>
/// <param name="Objective">The objective, by number.</param>
/// <param name="Title">Its title as the caller saw it.</param>
/// <param name="Phase">The phase it goes to, by number.</param>
/// <param name="After">The objective of that phase it follows, by number; <see cref="First"/> to go first; null for the end.</param>
public sealed record MoveObjective(string Objective, string Title, int Phase, string? After) : IPlanReshaping
{
    /// <summary>The word for "first in the phase" in place of an objective's number.</summary>
    public const string First = "start";

    /// <inheritdoc/>
    public ProjectDecision<PlanReshape> Decide(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);

        ShownPlan plan = new(project);

        if (plan.Objective(Objective, Title) is not { Found: { } moved })
        {
            return new ProjectDecision<PlanReshape>(plan.Objective(Objective, Title).Refusal!);
        }

        if (plan.Phase(Phase) is not { } to)
        {
            return new ProjectDecision<PlanReshape>(new ProjectRefusal(ProjectRefusalKind.NoSuchPhase) { Phase = Phase });
        }

        Objective? after = null;

        if (After is not null && !string.Equals(After, First, StringComparison.OrdinalIgnoreCase))
        {
            if (plan.Objective(After) is not { Found: { } found })
            {
                return new ProjectDecision<PlanReshape>(new ProjectRefusal(ProjectRefusalKind.NoSuchObjective) { Objective = After });
            }

            if (!to.Objectives.Any(each => each.Id == found.Id))
            {
                return new ProjectDecision<PlanReshape>(new ProjectRefusal(ProjectRefusalKind.NotInPhase) { Objective = After, Phase = Phase });
            }

            if (found.Id == moved.Id)
            {
                return new ProjectDecision<PlanReshape>(new ProjectRefusal(ProjectRefusalKind.SamePlace) { Objective = Objective });
            }

            after = found;
        }

        Phase source = plan.PhaseOf(moved);
        int left = source.Objectives.ToList().FindIndex(each => each.Id == moved.Id);
        ReshapedPlan shaped = new(project.State.Sections);
        shaped.Take(moved);
        IReadOnlyList<Objective> there = shaped.In(Phase);
        int index = after is not null ? there.ToList().FindIndex(each => each.Id == after.Id) + 1
            : After is null ? there.Count
            : 0;

        if (source.Number == Phase && index == left)
        {
            return new ProjectDecision<PlanReshape>(new ProjectRefusal(ProjectRefusalKind.SamePlace) { Objective = Objective });
        }

        shaped.Put(moved, Phase, index);
        string was = left == 0 ? "first" : $"after '{source.Objectives[left - 1].Title}'";
        string now = after is not null ? $"after '{after.Title}'" : After is null ? "at its end" : "first";
        string decision = $"Moved objective '{moved.Title}' from {plan.Named(source)}, {was}, to {plan.Named(to)}, {now}{plan.Renumbered(shaped)}";

        return new ProjectDecision<PlanReshape>(new PlanReshape(shaped.Sections, ProjectChangeKind.ObjectiveMoved, moved.Number, decision)
        {
            Renumbered = shaped.Renumbered,
            Number = shaped.NumberOf(moved),
        });
    }
}
