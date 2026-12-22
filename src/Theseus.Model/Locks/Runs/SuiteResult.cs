using System.Text.Json.Serialization;

namespace Theseus.Model.Locks;

/// <summary>What one test assembly did in a run, read from the runner's result file.</summary>
/// <param name="Assembly">The assembly's file name, or empty when the file names none.</param>
/// <param name="Executed">How many tests ran; a skipped one did not.</param>
/// <param name="Skipped">How many were skipped.</param>
/// <param name="Failed">How many failed.</param>
/// <param name="FailedTests">The full names of those that failed.</param>
/// <param name="Tests">The <see cref="TestName.Key"/> of each test that ran.</param>
public sealed record SuiteResult(string Assembly, int Executed, int Skipped, int Failed, IReadOnlyList<string> FailedTests, IReadOnlyList<string> Tests)
{
    /// <summary>The counts without which tests ran.</summary>
    [JsonIgnore]
    public SuiteResult WithoutTests => this with { Tests = [] };

    /// <summary>The counts alone, which say nothing of what a hidden scenario tests.</summary>
    [JsonIgnore]
    public SuiteResult CountsOnly => new(string.Empty, Executed, Skipped, Failed, [], []);
}
