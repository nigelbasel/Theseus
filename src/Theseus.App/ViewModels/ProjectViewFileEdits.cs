using Theseus.Model.Projects;
using Theseus.Model.Running;

namespace Theseus.App.ViewModels;

/// <summary>
/// The project view's edits on project.md, wired to the questions they ask (1.1c AC 8; 1.1d AC 34, 49): rename an
/// objective, and add an objective at the end of a phase. The shell's own <c>EditProject</c> writes
/// them; this type holds what each edit asks and what it writes, so a phase heading's Add objective… is tested as the
/// shell wires it.
/// </summary>
public static class ProjectViewFileEdits
{
    /// <summary>The edits for one project.</summary>
    /// <param name="project">The project's name.</param>
    /// <param name="editProject">
    /// Makes an edit to the project, saying <c>done</c> in the status bar, and calls back once it is written or when it is
    /// refused.
    /// </param>
    /// <param name="askObjective">Asks for a new objective's title and criteria, or null when cancelled.</param>
    /// <param name="askText">Asks for a line of text (title, prompt, current value), or null when cancelled.</param>
    /// <param name="redraw">
    /// Draws the view again from the file as last read: after an edit was refused, since a criterion or objective that no
    /// longer reads as shown means the view is older than the file, and after a switch that changes no file.
    /// </param>
    /// <param name="choose">Asks to choose one of a list, for the plan's shape menu; none is offered when null.</param>
    /// <param name="fileOf">The project's plan as last read, for the plan's shape menu.</param>
    /// <param name="today">The day a change to the plan's shape is dated.</param>
    /// <param name="decided">Told each decision an edit recorded in the plan, once it is written.</param>
    public static ProjectViewEdits For(string project, Action<string, Action<Project>, string, Action?, Action> editProject,
        Func<NewObjective?> askObjective, Func<string, string, string, string?> askText, Action redraw, ObjectiveRunModes? runModes = null,
        Func<string, string, IReadOnlyList<string>, int?>? choose = null, Func<ProjectFile?>? fileOf = null, Func<DateOnly>? today = null,
        Action<string>? decided = null)
    {
        ArgumentNullException.ThrowIfNull(editProject);
        ArgumentNullException.ThrowIfNull(askObjective);
        ArgumentNullException.ThrowIfNull(askText);
        ArgumentNullException.ThrowIfNull(redraw);

        void Write(Action<Project> edit, string done)
        {
            List<string> recorded = [];
            editProject(project, plan =>
            {
                int before = plan.Decisions.Count;
                edit(plan);
                recorded = [.. plan.Decisions.Skip(before).Select(decision => decision.Text)];
            }, done, () => recorded.ForEach(decision => decided?.Invoke(decision)), redraw);
        }

        return new ProjectViewEdits(
            objective =>
            {
                if (askText("Rename objective", $"Objective {objective.Number}'s title", objective.Title) is { } title && title != objective.Title)
                {
                    Write(plan => plan.RenameObjective(objective.Number, objective.Title, title),
                        $"Objective {objective.Number} of {project} is now {title}.");
                }
            },
            phase =>
            {
                if (askObjective() is { } objective)
                {
                    Write(plan => plan.AddObjective(phase, objective.Title, objective.Criteria).OrRefuse(),
                        $"Added objective {objective.Title} to phase {phase} of {project}.");
                }
            })
        {
            EditFile = Write,
            AskText = askText,
            ShapeItems = choose is null || fileOf is null || today is null ? null : objective => fileOf() is { } file
                ? new PlanShapeMenu(objective, file, new PlanShapeAsks(choose, askText),
                    (change, done) => Write(plan => plan.Reshape(change, today()).OrRefuse(), done)).Items
                : [],
            RunsHeadless = runModes is null ? null : objective => runModes.RunsHeadless(project, objective),
            ToggleHeadless = runModes is null ? null : objective =>
            {
                runModes.Toggle(project, objective);
                redraw();
            },
        };
    }
}
