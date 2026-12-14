using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Settings;

namespace Theseus.Model.Running;

// Safe to call from any thread: the project readings it is given are replaced whole, never changed in place.
public sealed class ObjectiveRunModes(ISettingsStore settings, Func<string, ProjectMember?> memberOf, Func<string, ProjectFileReading?> readingOf)
{
    public RunMode For(Workstream workstream)
    {
        ArgumentNullException.ThrowIfNull(workstream);

        TheseusSettings read = settings.Read();
        bool objectiveRunsHeadless = memberOf(workstream.Key) is { } member
            && readingOf(member.Project)?.File?.ObjectiveOf(member.Slug) is { } objective
            && read.RunsHeadless(member.Project, objective.Title);

        return RunModeChoice.For(workstream, read.ProjectRunModes, objectiveRunsHeadless);
    }

    public bool RunsHeadless(string project, ProjectObjective objective)
    {
        ArgumentNullException.ThrowIfNull(objective);

        return settings.Read().RunsHeadless(project, objective.Title);
    }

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
