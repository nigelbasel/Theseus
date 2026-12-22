using System.Globalization;
using System.Text.Json.Serialization;

namespace Theseus.Model.Projects;

/// <summary>What Theseus recorded of the tests a Tests card reported, kept beside its report.</summary>
/// <param name="Run">How many tests ran, or null when no result file was read, so the counts are the session's word.</param>
/// <param name="Failed">How many failed, or null likewise.</param>
/// <param name="EarlierFailures">Runs of the same commands on the same commit that failed before the ones counted.</param>
public sealed record RecordedTests(int? Run, int? Failed, IReadOnlyList<string> EarlierFailures)
{
    /// <summary>Whether the counts were read from result files.</summary>
    [JsonIgnore]
    public bool HasCounts => Run is not null;

    /// <summary>The recorded figures in words.</summary>
    [JsonIgnore]
    public string Figures => HasCounts
        ? string.Create(CultureInfo.InvariantCulture, $"{Run:N0} run, {Failed:N0} failed")
        : "commands on this commit, with no result file to count tests from";
}
