namespace Theseus.Model.Projects;

/// <summary>The criteria of a project's objectives under way that nobody works on and that do not say what they wait for.</summary>
/// <param name="file">The project's plan.</param>
/// <param name="isAtWork">Whether a card is at work: running, being checked, or waiting for its report to be accepted.</param>
public sealed class UnattendedCriteria(ProjectFile file, Func<string, bool> isAtWork)
{
    /// <summary>Them, in the plan's order.</summary>
    public IReadOnlyList<UnattendedCriterion> All =>
    [
        .. from objective in file.Objectives
           where objective.State == PlanState.UnderWay
           let cards = CardsOn(objective)
           where !cards.Any(isAtWork)
           from criterion in objective.Criteria
           where !criterion.IsTicked && criterion.Waiting is null
           select new UnattendedCriterion(objective.Title, criterion.Text, cards),
    ];

    // A card's last row is what it works on now: one that has moved on to another objective serves this one no more.
    private IReadOnlyList<string> CardsOn(ProjectObjective objective) =>
    [
        .. objective.Workstreams.Where(row => file.Workstreams.Last(each => IsSame(each.Workstream, row.Workstream)).Slug == row.Slug)
            .Select(row => row.Workstream),
    ];

    private static bool IsSame(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);
}
