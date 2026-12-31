namespace Theseus.Model.Projects;

/// <summary>One thing a reviewer found to fix.</summary>
/// <param name="Id">Its pass and place, such as "2.3", by which a later reviewer says it is fixed.</param>
/// <param name="Kind">What it is about.</param>
/// <param name="Text">The reviewer's comment, in full.</param>
public sealed record CheckFinding(string Id, FindingKind Kind, string Text)
{
    /// <summary>The weakened test it is about, by which a later pass knows it again; null for what a reviewer found.</summary>
    public TestWeakening? Weakening { get; init; }
}
