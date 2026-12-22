namespace Theseus.Model.Locks;

/// <summary>What the lock script says as it starts a command.</summary>
/// <param name="Command">The command as it runs, which may differ from the one the lock was asked for.</param>
/// <param name="HasUncommittedChanges">Whether files differ from the commit.</param>
/// <param name="Replaces">The run it stands in the place of, by its id, or null.</param>
public sealed record RunStart(string? Command, string? Commit, bool HasUncommittedChanges, string? Replaces = null);
