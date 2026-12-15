using System.Globalization;

namespace Theseus.Model.Projects;

/// <summary>
/// A project's plan as a caller saw it: finds the objective or criterion named, refusing when it is not there or no
/// longer reads as shown, and names a place by title for a decision row.
/// </summary>
/// <param name="project">The project.</param>
public sealed class ShownPlan(Project project)
{
    /// <summary>The objective numbered so, or why not: there is none, or its title is no longer the one shown.</summary>
    public (Objective? Found, ProjectRefusal? Refusal) Objective(string number, string shownTitle)
    {
        if (project.Objectives.FirstOrDefault(each => each.Number == number) is not { } found)
        {
            return (null, new ProjectRefusal(ProjectRefusalKind.NoSuchObjective) { Objective = number });
        }

        return string.Equals(found.Title, shownTitle?.Trim(), StringComparison.Ordinal)
            ? (found, null)
            : (null, new ProjectRefusal(ProjectRefusalKind.TitleChangedSince) { Objective = number, Text = found.Title });
    }

    /// <summary>The objective numbered so, or why not: there is none.</summary>
    public (Objective? Found, ProjectRefusal? Refusal) Objective(string number) =>
        project.Objectives.FirstOrDefault(each => each.Number == number) is { } found
            ? (found, null)
            : (null, new ProjectRefusal(ProjectRefusalKind.NoSuchObjective) { Objective = number });

    /// <summary>The criterion at a place of an objective, from 0, or why not: either is not there, or it no longer reads as shown.</summary>
    public (Objective? Owner, Criterion? Found, ProjectRefusal? Refusal) Criterion(string objective, int index, string shown)
    {
        if (project.Objectives.FirstOrDefault(each => each.Number == objective) is not { } owner)
        {
            return (null, null, new ProjectRefusal(ProjectRefusalKind.NoSuchObjective) { Objective = objective });
        }

        return owner.Criteria.ElementAtOrDefault(index) is { } found && string.Equals(found.Text, shown?.Trim(), StringComparison.Ordinal)
            ? (owner, found, null)
            : (null, null, new ProjectRefusal(ProjectRefusalKind.ChangedSince) { Objective = objective, Criterion = index + 1, Text = shown });
    }

    /// <summary>The phase numbered so, or null.</summary>
    public Phase? Phase(int number) => project.Phases.FirstOrDefault(each => each.Number == number);

    /// <summary>The phase an objective is in.</summary>
    public Phase PhaseOf(Objective objective)
    {
        ArgumentNullException.ThrowIfNull(objective);

        return project.Phases.First(phase => phase.Objectives.Any(each => each.Id == objective.Id));
    }

    /// <summary>"phase 4, Build" for a decision row.</summary>
    public string Named(Phase phase)
    {
        ArgumentNullException.ThrowIfNull(phase);

        return string.Create(CultureInfo.InvariantCulture, $"phase {phase.Number}, {phase.Name}");
    }

    /// <summary>"'Sell' in phase 1, Build" for a decision row.</summary>
    public string Named(Objective objective)
    {
        ArgumentNullException.ThrowIfNull(objective);

        return $"'{objective.Title}' in {Named(PhaseOf(objective))}";
    }

    /// <summary>"; renumbered 4.2 to 4.3", or empty when nothing was.</summary>
    public string Renumbered(ReshapedPlan shaped)
    {
        ArgumentNullException.ThrowIfNull(shaped);

        return shaped.Renumbered is { Length: > 0 } moved ? $"; renumbered {moved}" : string.Empty;
    }
}
