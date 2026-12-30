using System.Text.Json.Serialization;

namespace Theseus.Model.Projects;

/// <summary>
/// A hidden scenario's result as the building card may see it: its name, pass or fail, and one line. Its steps and
/// details stay in the holdout's results folder.
/// </summary>
/// <param name="Name">The scenario's name.</param>
/// <param name="Passed">Whether it passed.</param>
/// <param name="Reason">One line of reason.</param>
public sealed record ScenarioVerdict(string Name, bool Passed, string Reason)
{
    /// <summary>Whether its recorded run passed, or null when Theseus recorded none, so the verdict is the session's word.</summary>
    public bool? RecordedPassed { get; init; }

    /// <summary>What the user should know of that run beyond its result, or empty.</summary>
    public string RecordedNote { get; init; } = string.Empty;

    /// <summary>What to add beside the verdict of where it comes from.</summary>
    [JsonIgnore]
    public string Source => RecordedPassed switch
    {
        null => "the session's word",
        true when !Passed => "the session's word: its recorded run passed",
        _ => RecordedNote.Length == 0 ? "recorded by Theseus" : $"recorded by Theseus, {RecordedNote}",
    };
}
