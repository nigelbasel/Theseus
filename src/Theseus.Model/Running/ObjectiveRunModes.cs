using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Settings;

namespace Theseus.Model.Running;

/// <summary>
/// The mode a card runs in once its objective is known, and the owner's switch that makes an objective run its cards
/// headless. Safe to call from any thread: the project readings it is given are replaced whole, never changed in place.
/// </summary>
public sealed class ObjectiveRunModes(ISettingsStore settings, Func<string, ProjectMember?> memberOf, Func<string, ProjectFileReading?> readingOf)
{
    /// <summary>The mode the card runs in from its next start.</summary>
    public RunMode For(Workstream workstream)
    {
        ArgumentNullException.ThrowIfNull(workstream);

        TheseusSettings read = settings.Read();
        bool objectiveRunsHeadless = memberOf(workstream.Key) is { } member
            && readingOf(member.Project)?.File?.ObjectiveOf(member.Slug) is { } objective
            && read.RunsHeadless(member.Project, objective.Title);

        return RunModeChoice.For(workstream, read.ProjectRunModes, objectiveRunsHeadless);
    }

    /// <summary>Whether the objective runs its cards headless.</summary>
    public bool RunsHeadless(string project, ProjectObjective objective)
    {
        ArgumentNullException.ThrowIfNull(objective);

        return settings.Read().RunsHeadless(project, objective.Title);
    }

    /// <summary>Switches the objective between running its cards headless and as each card's project says; returns the new state.</summary>
    public bool Toggle(string project, ProjectObjective objective)
    {
        ArgumentNullException.ThrowIfNull(objective);

        TheseusSettings read = settings.Read();
        bool headless = !read.RunsHeadless(project, objective.Title);
        List<string> titles = [.. read.HeadlessObjectives.GetValueOrDefault(project) ?? []];
        titles.RemoveAll(title => string.Equals(title, objective.Title, StringComparison.Ordinal));

        if (headless)
        {
            titles.Add(objective.Title);
        }

        Dictionary<string, IReadOnlyList<string>> changed = read.HeadlessObjectives
            .Where(pair => !string.Equals(pair.Key, project, StringComparison.Ordinal))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        if (titles.Count > 0)
        {
            changed[project] = titles;
        }

        settings.Write(read with { HeadlessObjectives = changed });

        return headless;
    }
}
