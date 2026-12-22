using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>
/// The edits the project view offers on its project's file (1.1c AC 8), each made by the shell through
/// <see cref="Theseus.Model.Projects.IProjectReadings"/>: Rename objective… from a piece's Objective section or an
/// objective heading in Properties (1.1d AC 34, 49), and Add objective… from a phase heading (1.1d AC 49).
/// </summary>
/// <param name="EditObjective">Asks a new title for an objective as the view shows it, and writes it.</param>
/// <param name="AddObjective">Asks for a new objective and adds it at the end of a phase, by its number; null when not offered.</param>
public sealed record ProjectViewEdits(
    Action<ProjectObjective> EditObjective,
    Action<int>? AddObjective = null)
{
    /// <summary>
    /// Writes an edit to the project file, saying its second argument in the status bar when done; the actions on waits
    /// use it. Null where the view cannot write.
    /// </summary>
    public Action<Action<Project>, string>? EditFile { get; init; }

    /// <summary>Asks a line of text: title, label and starting value; null when cancelled.</summary>
    public Func<string, string, string, string?>? AskText { get; init; }

    /// <summary>Asks for a reason, in a box with room for it; null when cancelled.</summary>
    public Func<ReasonAsked, string?>? AskReason { get; init; }

    public Func<ProjectObjective, bool>? RunsHeadless { get; init; }

    public Action<ProjectObjective>? ToggleHeadless { get; init; }

    /// <summary>An objective's menu items that move, merge or remove it or its criteria; null where the view cannot change the plan.</summary>
    public Func<ProjectObjective, IReadOnlyList<PieceActionViewModel>>? ShapeItems { get; init; }
}
