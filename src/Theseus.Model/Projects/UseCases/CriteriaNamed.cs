using Theseus.Model.Links;

namespace Theseus.Model.Projects.UseCases;

/// <summary>The criteria a report names as it is filed, with how each reads in its card's project.</summary>
/// <param name="memberOf">A card's project and slug, by its key.</param>
/// <param name="planOf">A project's plan, by its name; null when it cannot be read.</param>
/// <param name="read">A file's text; null when it cannot be read.</param>
public sealed class CriteriaNamed(Func<string, ProjectMember?> memberOf, Func<string, ProjectFile?> planOf, Func<string, string?> read)
{
    /// <summary>Those the plan has, or null when the card is in no project, or its plan or the report cannot be read.</summary>
    public IReadOnlyList<ReportedCriterion>? In(string cardKey, string document)
    {
        if (memberOf(cardKey) is not { } member || planOf(member.Project) is not { } plan || read(document) is not { } report)
        {
            return null;
        }

        IReadOnlyList<DeliveredCriterion> named = new DeliveredCriteria(report).Criteria;

        return [.. new PlanCriteria(plan).All.Where(each => named.Contains(new DeliveredCriterion(each.Objective, each.Place)))];
    }
}
