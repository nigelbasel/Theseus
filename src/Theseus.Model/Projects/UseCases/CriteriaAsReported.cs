using Theseus.Model.Links;

namespace Theseus.Model.Projects.UseCases;

/// <summary>Compares the criteria a report named, as they read when it was filed, with the plan as it is.</summary>
/// <param name="reported">The criteria as the report was filed, or null when their wording was not kept.</param>
/// <param name="plan">Every criterion of the plan as it is.</param>
public sealed class CriteriaAsReported(IReadOnlyList<ReportedCriterion>? reported, IReadOnlyList<ReportedCriterion> plan)
{
    /// <summary>Every criterion filed whose number now means another, or none.</summary>
    public IReadOnlyList<ChangedCriterion> Changed =>
        [.. (reported ?? []).Select(each => ChangeOf(new DeliveredCriterion(each.Objective, each.Place))).OfType<ChangedCriterion>()];

    /// <summary>How a criterion the report names has changed, or null when it reads as it did or cannot be compared.</summary>
    public ChangedCriterion? ChangeOf(DeliveredCriterion named)
    {
        ArgumentNullException.ThrowIfNull(named);

        string? was = TextAt(reported ?? [], named);
        string? now = TextAt(plan, named);

        if (reported is null || string.Equals(was, now, StringComparison.Ordinal))
        {
            return null;
        }

        return new ChangedCriterion(named, was, plan.FirstOrDefault(each => was is not null && string.Equals(each.Text, was, StringComparison.Ordinal)) is { } moved
            ? new DeliveredCriterion(moved.Objective, moved.Place)
            : null);
    }

    private string? TextAt(IReadOnlyList<ReportedCriterion> criteria, DeliveredCriterion named) =>
        criteria.FirstOrDefault(each => each.Objective == named.Objective && each.Place == named.Place)?.Text;
}
