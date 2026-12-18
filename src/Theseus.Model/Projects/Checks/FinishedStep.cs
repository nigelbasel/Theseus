namespace Theseus.Model.Projects;

/// <summary>A coding step whose work has landed or been reported, so its review and tests never pause it nor ask the owner.</summary>
/// <param name="Why">Why, such as "its work has landed in nigel/theseus".</param>
/// <param name="HasLanded">Whether its work is in the primary branch, so what a pass still finds is the project's to fix.</param>
public sealed record FinishedStep(string Why, bool HasLanded)
{
    /// <summary>When it reported back as done, with no more work given it since; null when it has not.</summary>
    public DateTimeOffset? ReportedUtc { get; init; }

    /// <summary>Whether its session carries on after landing a part, so what a pass finds is still its own to fix.</summary>
    public bool GoesOn { get; init; }
}
