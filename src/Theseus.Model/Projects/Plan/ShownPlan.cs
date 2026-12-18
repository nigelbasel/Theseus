using System.Diagnostics.CodeAnalysis;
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
    public bool TryObjective(string number, string shownTitle, [NotNullWhen(true)] out Objective? found,
        [NotNullWhen(false)] out ProjectRefusal? refusal)
    {
        if (!TryObjective(number, out found, out refusal))
        {
            return false;
        }

        if (string.Equals(found.Title, shownTitle?.Trim(), StringComparison.Ordinal))
        {
            return true;
        }

        refusal = new ProjectRefusal(ProjectRefusalKind.TitleChangedSince) { Objective = number, Text = found.Title };
        found = null;

        return false;
    }

    /// <summary>The objective numbered so, or why not: there is none.</summary>
    public bool TryObjective(string number, [NotNullWhen(true)] out Objective? found, [NotNullWhen(false)] out ProjectRefusal? refusal)
    {
        found = project.Objectives.FirstOrDefault(each => each.Number == number);
        refusal = found is null ? new ProjectRefusal(ProjectRefusalKind.NoSuchObjective) { Objective = number } : null;

        return found is not null;
    }

    /// <summary>The criterion at a place of an objective, from 0, or why not: either is not there, or it no longer reads as shown.</summary>
    public bool TryCriterion(string objective, int index, string shown, [NotNullWhen(true)] out Objective? owner,
        [NotNullWhen(true)] out Criterion? found, [NotNullWhen(false)] out ProjectRefusal? refusal)
    {
        found = null;

        if (!TryObjective(objective, out owner, out refusal))
        {
            return false;
        }

        if (owner.Criteria.ElementAtOrDefault(index) is { } at && string.Equals(at.Text, shown?.Trim(), StringComparison.Ordinal))
        {
            found = at;

            return true;
        }

        owner = null;
        refusal = new ProjectRefusal(ProjectRefusalKind.ChangedSince) { Objective = objective, Criterion = index + 1, Text = shown };

        return false;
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
