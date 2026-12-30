using System.Globalization;
using System.Text.Json.Serialization;

namespace Theseus.Model.Projects;

/// <summary>What Theseus recorded of the tests a Tests card reported, kept beside its report.</summary>
/// <param name="Run">How many tests ran, or null when no result file was read, so the counts are the session's word.</param>
/// <param name="Failed">How many failed, or null likewise.</param>
/// <param name="Notes">Runs on the same commit that the counts leave out and the user should know of: one that failed before, or was replaced.</param>
/// <param name="Uncounted">The commands that wrote no result file, each with how it ended, so that no count includes them.</param>
public sealed record RecordedTests(int? Run, int? Failed, IReadOnlyList<string> Notes, IReadOnlyList<string> Uncounted)
{
    /// <summary>Whether any counts were read from result files.</summary>
    [JsonIgnore]
    public bool HasCounts => Run is not null;

    /// <summary>The recorded figures in words, with the commands they leave out.</summary>
    [JsonIgnore]
    public string Figures => HasCounts
        ? string.Create(CultureInfo.InvariantCulture, $"{Run:N0} run, {Failed:N0} failed") + (Uncounted.Count == 0 ? string.Empty : $", and no counts for {string.Join(", ", Uncounted)}")
        : $"no counts, only {string.Join(", ", Uncounted)}";
}
