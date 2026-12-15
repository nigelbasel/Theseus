using System.Text.Json.Nodes;

namespace Theseus.Model.Mcp;

/// <summary>The definitions of the plan's shape tools for tools/list: plain help and an example each.</summary>
public sealed class PlanShapeToolList
{
    private const string Recorded =
        " Theseus records the change as a dated decision row that names both places by title; never edit project.md by hand to do this.";

    /// <summary>The six definitions.</summary>
    public IReadOnlyList<JsonObject> Definitions { get; } =
    [
        Tool(PlanShapeTools.MoveObjectiveName,
            "Move an objective of project.md to another place: first in a phase, after one of its objectives, or at its end. The "
            + "objectives after the place it left move up one and those after its new place move down one; numbers in Waiting, "
            + "Evidence and Rounds lines follow their objective, and its criteria, ticks and cards go with it." + Recorded
            + " Example: {\"objective\": \"4.21\", \"title\": \"Plain words\", \"phase\": 4, \"after\": \"4.26\"}.",
            new JsonObject
            {
                ["objective"] = Text("The objective's number now, such as 4.21."),
                ["title"] = Text("Its title as project.md has it, checked before it moves."),
                ["phase"] = Whole("The phase it goes to, by number; its own phase to move it within the phase."),
                ["after"] = Text("Optional: the number of the objective of that phase it follows, or start to go first. Left out, it goes to the end of the phase."),
            },
            "objective", "title", "phase"),
        Tool(PlanShapeTools.MoveCriterionName,
            "Move one acceptance criterion to the end of another objective's criteria, with its tick, Evidence and Waiting lines. "
            + "Refused when that objective has the same criterion already: use merge_criterion then." + Recorded
            + " Example: {\"objective\": \"4.3\", \"criterion\": 2, \"text\": \"<its text>\", \"into\": \"4.4\"}.",
            new JsonObject
            {
                ["objective"] = Text("The objective it is in now, such as 4.3."),
                ["criterion"] = Whole("Its number in that objective, from 1."),
                ["text"] = Text("Its text as project.md has it, checked before it moves."),
                ["into"] = Text("The objective it goes to, by number."),
            },
            "objective", "criterion", "text", "into"),
        Tool(PlanShapeTools.RemoveCriterionName,
            "Remove one acceptance criterion from its objective: one delivered elsewhere, retired, or no longer wanted. Say why; "
            + "the reason is kept in the decision row." + Recorded
            + " Example: {\"objective\": \"4.12\", \"criterion\": 3, \"text\": \"<its text>\", \"why\": \"delivered by Defects found in use\"}.",
            new JsonObject
            {
                ["objective"] = Text("The objective's number."),
                ["criterion"] = Whole("The criterion's number in the objective, from 1."),
                ["text"] = Text("Its text as project.md has it, checked before it goes."),
                ["why"] = Text("Why it goes, in one line."),
            },
            "objective", "criterion", "text"),
        Tool(PlanShapeTools.MergeCriterionName,
            "Merge a criterion into another that says the same, in the same objective or another, so the plan keeps one. The one "
            + "kept keeps its words, and takes the other's tick and Evidence when it is not met and the other is." + Recorded
            + " Example: {\"objective\": \"4.9\", \"criterion\": 4, \"text\": \"<its text>\", \"into\": \"4.2\", \"into_criterion\": 1, \"into_text\": \"<its text>\"}.",
            new JsonObject
            {
                ["objective"] = Text("The objective of the criterion that goes."),
                ["criterion"] = Whole("Its number there, from 1."),
                ["text"] = Text("Its text as project.md has it."),
                ["into"] = Text("The objective of the criterion kept."),
                ["into_criterion"] = Whole("The kept criterion's number there, from 1."),
                ["into_text"] = Text("The kept criterion's text as project.md has it."),
            },
            "objective", "criterion", "text", "into", "into_criterion", "into_text"),
        Tool(PlanShapeTools.RemoveObjectiveName,
            "Remove an empty objective: one with no cards and no criteria. Move, merge or remove its criteria first, or merge the "
            + "whole objective into another with merge_objectives. The objectives after it move up one." + Recorded
            + " Example: {\"objective\": \"2.4\", \"title\": \"<its title>\", \"why\": \"its work moved to 3.1\"}.",
            new JsonObject
            {
                ["objective"] = Text("The objective's number."),
                ["title"] = Text("Its title as project.md has it, checked before it goes."),
                ["why"] = Text("Optional: why it goes, in one line."),
            },
            "objective", "title"),
        Tool(PlanShapeTools.MergeObjectivesName,
            "Merge an objective with no cards into another: its criteria go to the end of the other's with their ticks and "
            + "Evidence, one the other has already is folded into it, its prose goes under the other's, and references to its "
            + "number follow the objective it went into. The objectives after it move up one." + Recorded
            + " Example: {\"objective\": \"3.6\", \"title\": \"<its title>\", \"into\": \"5.2\", \"into_title\": \"Lessons\"}.",
            new JsonObject
            {
                ["objective"] = Text("The objective that goes, by number."),
                ["title"] = Text("Its title as project.md has it."),
                ["into"] = Text("The objective it goes into, by number."),
                ["into_title"] = Text("That objective's title as project.md has it."),
            },
            "objective", "title", "into", "into_title"),
    ];

    private static JsonObject Tool(string name, string description, JsonObject properties, params string[] required) => new()
    {
        ["name"] = name,
        ["description"] = description,
        ["inputSchema"] = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = new JsonArray([.. required.Select(field => (JsonNode?)field)]),
        },
    };

    private static JsonObject Text(string description) => new() { ["type"] = "string", ["description"] = description };

    private static JsonObject Whole(string description) => new() { ["type"] = "integer", ["description"] = description };
}
