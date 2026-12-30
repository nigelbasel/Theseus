using System.Text.Json.Serialization;

namespace Theseus.Model.Projects;

/// <summary>
/// A builder's note, accepted by the reviewer, on a test Theseus found weakened: that it expected the wrong thing, or that it was
/// moved unchanged and is now at <see cref="MovedTo"/>.
/// </summary>
/// <param name="Weakening">What Theseus found, as <see cref="TestWeakening.Text"/> says it.</param>
/// <param name="Why">Why the reviewer accepts it.</param>
public sealed record AcceptedTestNote(string Weakening, string Why)
{
    /// <summary>Where the test is now, as its file and its name; empty when the note says it expected the wrong thing.</summary>
    public string MovedTo { get; init; } = string.Empty;

    /// <summary>The note as the review's comments keep it.</summary>
    [JsonIgnore]
    public string Text => MovedTo.Length > 0
        ? $"Accepted, since the test was moved unchanged to {MovedTo}: {Weakening}. {Why}"
        : $"Accepted, since the test expected the wrong thing: {Weakening}. {Why}";
}
