using Theseus.Model.Links;

namespace Theseus.Model.Projects.UseCases;

/// <summary>Every criterion of a plan with its number and wording, whichever way the plan was read.</summary>
public sealed class PlanCriteria
{
    /// <summary>Those of a project being changed.</summary>
    public PlanCriteria(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);

        All = [.. project.Objectives.SelectMany(each => each.Criteria.Select((criterion, at) => new ReportedCriterion(each.Number, at + 1, criterion.Text, each.Title)))];
    }

    /// <summary>Those of a project as it was read.</summary>
    public PlanCriteria(ProjectFile plan)
    {
        ArgumentNullException.ThrowIfNull(plan);

        All = [.. plan.Objectives.SelectMany(each => each.Criteria.Select((criterion, at) => new ReportedCriterion(each.Number, at + 1, criterion.Text, each.Title)))];
    }

    /// <summary>In the plan's order.</summary>
    public IReadOnlyList<ReportedCriterion> All { get; }
}
