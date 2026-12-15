using System.Text.Json.Nodes;
using Theseus.Model.Projects;
using Theseus.Model.Projects.UseCases;

namespace Theseus.Model.Mcp;

/// <summary>
/// The tools that change the plan's shape: move an objective, move, merge or remove a criterion, and remove or merge an
/// empty objective. Each reads its arguments into the same use case the board's objective menu makes.
/// </summary>
public sealed class PlanShapeTools
{
    /// <summary>move_objective.</summary>
    public const string MoveObjectiveName = "move_objective";

    /// <summary>move_criterion.</summary>
    public const string MoveCriterionName = "move_criterion";

    /// <summary>remove_criterion.</summary>
    public const string RemoveCriterionName = "remove_criterion";

    /// <summary>merge_criterion.</summary>
    public const string MergeCriterionName = "merge_criterion";

    /// <summary>remove_objective.</summary>
    public const string RemoveObjectiveName = "remove_objective";

    /// <summary>merge_objectives.</summary>
    public const string MergeObjectivesName = "merge_objectives";

    /// <summary>The tools' names.</summary>
    public static IReadOnlyList<string> Names { get; } =
        [MoveObjectiveName, MoveCriterionName, RemoveCriterionName, MergeCriterionName, RemoveObjectiveName, MergeObjectivesName];

    /// <summary>The change a tool's arguments ask for, or what the tool needs when they do not name one.</summary>
    public (IPlanReshaping? Change, string Usage) Read(string name, JsonObject arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        ToolArguments given = new(arguments);

        return name switch
        {
            MoveObjectiveName => (given.Text("objective") is { } objective && given.Text("title") is { } title && given.Number("phase") is { } phase
                ? new MoveObjective(objective, title, phase, given.Text("after"))
                : null, "move_objective needs the objective's number, its title as the plan has it, and the phase it goes to."),
            MoveCriterionName => (given.Criterion() is { } at && given.Text("into") is { } into
                ? new MoveCriterion(at.Objective, at.Index, at.Text, into)
                : null, "move_criterion needs the objective's number, the criterion's number from 1, its text as the plan has it, and the objective it goes into."),
            RemoveCriterionName => (given.Criterion() is { } at
                ? new RemoveCriterion(at.Objective, at.Index, at.Text, given.Text("why"))
                : null, "remove_criterion needs the objective's number, the criterion's number from 1 and its text as the plan has it."),
            MergeCriterionName => (given.Criterion() is { } at && given.Text("into") is { } into && given.Number("into_criterion") is { } kept
                                   && given.Text("into_text") is { } keptText
                ? new MergeCriterion(at.Objective, at.Index, at.Text, into, kept - 1, keptText)
                : null, "merge_criterion needs the criterion that goes (objective, criterion, text) and the one kept (into, into_criterion, into_text)."),
            RemoveObjectiveName => (given.Text("objective") is { } objective && given.Text("title") is { } title
                ? new RemoveObjective(objective, title, given.Text("why"))
                : null, "remove_objective needs the objective's number and its title as the plan has it."),
            MergeObjectivesName => (given.Text("objective") is { } objective && given.Text("title") is { } title
                                    && given.Text("into") is { } into && given.Text("into_title") is { } intoTitle
                ? new MergeObjectives(objective, title, into, intoTitle)
                : null, "merge_objectives needs the objective that goes (objective, title) and the one it goes into (into, into_title)."),
            _ => (null, $"Unknown tool: {name}"),
        };
    }
}
