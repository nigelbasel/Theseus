namespace Theseus.Model.Projects;

/// <summary>What a piece of work says of its lessons: the file it wrote, or why it skipped them.</summary>
/// <param name="File">The full path of its lessons, or null when it skipped them.</param>
/// <param name="SkippedBecause">Why it skipped them, or null when it wrote them.</param>
public sealed record PieceLessons(string? File, string? SkippedBecause);
