namespace Theseus.Model.Locks;

/// <summary>How a run held through the lock ended, against the commit and command it ran, for telling a repeat apart.</summary>
/// <param name="PeakBytes">How far free memory fell while it ran, when it was measured.</param>
/// <param name="Purpose">The suite or build, which a size in the memory rule is keyed by.</param>
public sealed record RunResult(string? Card, string? Commit, string? Command, int ExitCode, DateTimeOffset WhenUtc, string? Who = null,
    long? PeakBytes = null, string? Purpose = null);
