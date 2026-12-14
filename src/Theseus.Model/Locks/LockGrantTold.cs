namespace Theseus.Model.Locks;

/// <summary>How a queued request's session was told of its grant.</summary>
/// <param name="Left">Whether the notice was left for the session's next turn.</param>
/// <param name="Detail">What happened, as the lock history records it.</param>
public sealed record LockGrantTold(bool Left, string Detail);
