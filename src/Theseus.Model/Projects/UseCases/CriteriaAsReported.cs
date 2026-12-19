using Theseus.Model.Links;

namespace Theseus.Model.Projects.UseCases;

/// <summary>Compares the criteria a report named, as they read when it was filed, with the plan as it is.</summary>
/// <param name="reported">The criteria as the report was filed, or null when their wording was not kept.</param>
/// <param name="plan">Every criterion of the plan as it is.</param>
public sealed class CriteriaAsReported(IReadOnlyList<ReportedCriterion>? reported, IReadOnlyList<ReportedCriterion> plan)
{
    /// <summary>How a criterion the report names has changed, or null when it is the one it was or cannot be compared.</summary>
    public ChangedCriterion? ChangeOf(DeliveredCriterion named)
    {
        ArgumentNullException.ThrowIfNull(named);

        if (reported is null)
        {
            return null;
        }

        ReportedCriterion? now = At(plan, named);

        if (At(reported, named) is not { } was)
        {
            return now is null ? null : new ChangedCriterion(named, null, null);
        }

        return now is not null && SameWording(was, now) && SameObjective(was, now) ? null : Moved(named, was);
    }

    private static ReportedCriterion? At(IReadOnlyList<ReportedCriterion> criteria, DeliveredCriterion named) =>
        criteria.FirstOrDefault(each => each.Objective == named.Objective && each.Place == named.Place);

    private static bool SameWording(ReportedCriterion one, ReportedCriterion other) => string.Equals(one.Text, other.Text, StringComparison.Ordinal);

    private static bool SameTitle(ReportedCriterion one, ReportedCriterion other) => string.Equals(one.Title, other.Title, StringComparison.Ordinal);

    // An objective whose old title is nowhere in the plan was renamed, not moved.
    private bool SameObjective(ReportedCriterion was, ReportedCriterion now) => SameTitle(was, now) || !plan.Any(each => SameTitle(was, each));

    private ChangedCriterion Moved(DeliveredCriterion named, ReportedCriterion was)
    {
        List<ReportedCriterion> alike = [.. plan.Where(each => SameWording(was, each))];
        List<ReportedCriterion> inItsObjective = [.. alike.Where(each => SameTitle(was, each))];

        DeliveredCriterion? now = (inItsObjective.Count > 0 ? inItsObjective : alike) is [{ } only] ? new DeliveredCriterion(only.Objective, only.Place) : null;

        return new ChangedCriterion(named, was.Text, now) { IsInItsObjective = now is not null && inItsObjective.Count > 0 };
    }
}
