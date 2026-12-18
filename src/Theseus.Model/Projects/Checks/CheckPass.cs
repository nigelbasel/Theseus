using System.Text.Json.Serialization;

namespace Theseus.Model.Projects;

/// <summary>One pass of review and tests over a coding step: one line of the step's <c>checks.jsonl</c>.</summary>
/// <param name="Pass">Its number, from 1.</param>
/// <param name="Review">What the reviewer reported.</param>
/// <param name="Tests">What the tester reported.</param>
public sealed record CheckPass(int Pass, ReviewHalf Review, TestsHalf Tests)
{
    /// <summary>The commit checked.</summary>
    public string Commit => Review.Commit;

    /// <summary>Whether this pass found nothing to fix and nothing that counts against the step failed.</summary>
    public bool IsClean => Review.Findings.Count == 0 && Tests.Passed;

    /// <summary>How many tests and hidden scenarios failed.</summary>
    [JsonIgnore]
    public int Failures => Tests.Failed + Tests.ScenariosFailed;

    /// <summary>When both its halves were in.</summary>
    [JsonIgnore]
    public DateTimeOffset FinishedUtc => Review.AtUtc > Tests.AtUtc ? Review.AtUtc : Tests.AtUtc;
}
