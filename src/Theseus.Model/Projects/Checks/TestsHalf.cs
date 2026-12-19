using System.Text.Json.Serialization;

namespace Theseus.Model.Projects;

/// <summary>What the Tests card reported for one pass.</summary>
/// <param name="Card">The Tests card's key.</param>
/// <param name="Commit">The commit it tested.</param>
/// <param name="Run">How many tests ran.</param>
/// <param name="Failed">How many failed that pass on the step's base commit, so count against it.</param>
/// <param name="Failures">The failures counted, by name with their message, or empty.</param>
/// <param name="Scenarios">Each hidden scenario that names the step, with its verdict only.</param>
/// <param name="AtUtc">When it reported.</param>
public sealed record TestsHalf(
    string Card,
    string Commit,
    int Run,
    int Failed,
    string Failures,
    IReadOnlyList<ScenarioVerdict> Scenarios,
    DateTimeOffset AtUtc)
{
    /// <summary>The commit the step's branch was made from or last merged, where the failing tests were run again; empty when none was.</summary>
    public string BaseCommit { get; init; } = string.Empty;

    /// <summary>The tests that fail on the base commit too.</summary>
    public IReadOnlyList<BaseFailure> FailingOnBase { get; init; } = [];

    /// <summary>The primary's commit what was found was checked again on; empty when it was not.</summary>
    public string PrimaryCommit { get; init; } = string.Empty;

    /// <summary>Whether the work had landed and everything found in it was checked again there, so what is left still holds.</summary>
    public bool IsRechecked { get; init; }

    /// <summary>What was found that is fixed there.</summary>
    public IReadOnlyList<FixedSince> FixedSince { get; init; } = [];

    /// <summary>Whether every scenario passed, and every test but those that fail on the base commit too.</summary>
    public bool Passed => Failed == 0 && Scenarios.All(scenario => scenario.Passed);

    /// <summary>How many hidden scenarios failed.</summary>
    [JsonIgnore]
    public int ScenariosFailed => Scenarios.Count(scenario => !scenario.Passed);
}
