using System.Text.Json.Nodes;

namespace Theseus.Model.Mcp;

/// <summary>A tool call's arguments, read by name.</summary>
/// <param name="arguments">The arguments as sent.</param>
public sealed class ToolArguments(JsonObject arguments)
{
    /// <summary>A text argument, trimmed; null when missing or blank.</summary>
    public string? Text(string name) =>
        arguments[name] is JsonValue value && value.TryGetValue<string>(out string? text) && text.Trim().Length > 0 ? text.Trim() : null;

    /// <summary>A whole-number argument; null when missing or not a number.</summary>
    public int? Number(string name) =>
        arguments[name] is JsonValue value && value.TryGetValue<int>(out int number) ? number : null;

    /// <summary>A criterion named by objective, criterion (its number from 1) and text, with its place from 0; null when one is missing.</summary>
    public (string Objective, int Index, string Text)? Criterion() =>
        Text("objective") is { } objective && Number("criterion") is { } number && Text("text") is { } text
            ? (objective, number - 1, text)
            : null;
}
