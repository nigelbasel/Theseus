namespace Theseus.Model.Projects;

/// <summary>What the Review card reported for one pass.</summary>
/// <param name="Card">The Review card's key.</param>
/// <param name="Commit">The commit it reviewed.</param>
/// <param name="Findings">What it found to fix in this pass.</param>
/// <param name="Fixed">The ids of earlier findings it saw fixed.</param>
/// <param name="Comments">Its comments, in full.</param>
/// <param name="AtUtc">When it reported.</param>
public sealed record ReviewHalf(
    string Card,
    string Commit,
    IReadOnlyList<CheckFinding> Findings,
    IReadOnlyList<string> Fixed,
    string Comments,
    DateTimeOffset AtUtc)
{
    /// <summary>The primary's commit what was found was checked again on; empty when it was not.</summary>
    public string PrimaryCommit { get; init; } = string.Empty;

    /// <summary>Whether the work had landed and everything found in it was checked again there, so what is left still holds.</summary>
    public bool IsRechecked { get; init; }

    /// <summary>The builder's notes on weakened tests that it accepted.</summary>
    public IReadOnlyList<AcceptedTestNote> AcceptedTestNotes { get; init; } = [];

    /// <summary>The commits Theseus compared the step's tests from; empty when it could not.</summary>
    public IReadOnlyList<string> ComparedFrom { get; init; } = [];

    /// <summary>The step's commit Theseus compared, or could not; empty when it was not found.</summary>
    public string ComparedTo { get; init; } = string.Empty;

    /// <summary>What was found that is fixed there.</summary>
    public IReadOnlyList<FixedSince> FixedSince { get; init; } = [];
}
