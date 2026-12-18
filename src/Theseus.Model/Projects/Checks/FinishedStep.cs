namespace Theseus.Model.Projects;

/// <summary>A coding step whose work is over, so its review and tests never pause it nor ask the owner.</summary>
/// <param name="Why">Why it is over, such as "its work has landed in nigel/theseus".</param>
/// <param name="HasLanded">Whether its work is in the primary branch, so what a pass still finds is the project's to fix.</param>
public sealed record FinishedStep(string Why, bool HasLanded);
