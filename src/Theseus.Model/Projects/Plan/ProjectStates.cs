namespace Theseus.Model.Projects;

/// <summary>Works out the state of a project's objectives and phases from its plan and the cards at work.</summary>
/// <param name="activeCards">The cards at work now.</param>
public sealed class ProjectStates(IReadOnlySet<string> activeCards)
{
    /// <summary>The states with no card at work.</summary>
    public ProjectStates()
        : this(new HashSet<string>())
    {
    }

    /// <summary>An objective's state.</summary>
    /// <param name="objective">The objective.</param>
    /// <param name="phase">Its phase: one put off puts its objectives off.</param>
    public PlanState Of(Objective objective, Phase phase)
    {
        ArgumentNullException.ThrowIfNull(objective);
        ArgumentNullException.ThrowIfNull(phase);

        if (objective.IsDone)
        {
            return PlanState.Done;
        }

        if (objective.Members.Any(member => activeCards.Contains(member.Card)))
        {
            return PlanState.UnderWay;
        }

        if (objective.IsLater || phase.IsLater)
        {
            return PlanState.Later;
        }

        return objective.Criteria.Any(criterion => criterion.IsMet) ? PlanState.UnderWay : PlanState.Next;
    }

    /// <summary>A phase's state.</summary>
    public PlanState Of(Phase phase)
    {
        ArgumentNullException.ThrowIfNull(phase);

        List<PlanState> states = [.. phase.Objectives.Select(objective => Of(objective, phase))];
        List<PlanState> wanted = [.. states.Where(state => state != PlanState.Later)];

        if (wanted.Count > 0 && wanted.All(state => state == PlanState.Done))
        {
            return PlanState.Done;
        }

        if (phase.IsLater && !states.Contains(PlanState.UnderWay))
        {
            return PlanState.Later;
        }

        return states.Contains(PlanState.UnderWay) || states.Contains(PlanState.Done) ? PlanState.UnderWay : PlanState.Next;
    }
}
