namespace Theseus.App.ViewModels;

/// <summary>A readable project offered by Add to project…, with its objectives.</summary>
/// <param name="Name">The project's name.</param>
/// <param name="Title">Its title.</param>
/// <param name="Objectives">Its objectives.</param>
public sealed record ProjectOption(string Name, string Title, IReadOnlyList<ObjectiveOption> Objectives)
{
    /// <summary>
    /// Which to choose when the window opens: the project it was asked from (1.1e AC 6), else the only one, else none.
    /// </summary>
    public static int IndexToChoose(IReadOnlyList<ProjectOption> projects, string? chosen)
    {
        ArgumentNullException.ThrowIfNull(projects);

        int index = chosen is null
            ? -1
            : projects.ToList().FindIndex(project => string.Equals(project.Name, chosen, StringComparison.OrdinalIgnoreCase));

        return index >= 0 ? index : projects.Count == 1 ? 0 : -1;
    }

    public IReadOnlyList<ObjectiveOption> Matching(string search, bool showDone)
    {
        ArgumentNullException.ThrowIfNull(search);

        string[] words = search.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return
        [
            .. Objectives
                .Where(objective => (showDone || !objective.IsDone)
                                    && words.All(word => objective.Text.Contains(word, StringComparison.CurrentCultureIgnoreCase)))
                .OrderBy(objective => string.Equals(objective.Number, search.Trim(), StringComparison.Ordinal) ? 0 : 1)
                .ThenBy(objective => objective.Rank),
        ];
    }
}
