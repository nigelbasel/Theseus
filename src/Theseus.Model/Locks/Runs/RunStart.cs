namespace Theseus.Model.Locks;

/// <summary>What the lock script says as it starts a command.</summary>
/// <param name="Command">The command as it runs, which may differ from the one the lock was asked for.</param>
/// <param name="Commit">The commit checked out.</param>
/// <param name="HasUncommittedChanges">Whether files differ from that commit.</param>
public sealed record RunStart(string? Command, string? Commit, bool HasUncommittedChanges);
