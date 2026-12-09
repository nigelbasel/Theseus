using Theseus.Model.Launching;

namespace Theseus.App.Services;

/// <summary>How one launch went: the session it started, or why it did not start.</summary>
/// <param name="SessionId">The session started, or null when none was.</param>
/// <param name="Refusal">Why the tab was refused, when it was.</param>
/// <param name="Block">The breaker or limit that refused it, when one did.</param>
public sealed record LaunchOutcome(string? SessionId, string? Refusal, StartBlock? Block)
{
    /// <summary>What was done before it opened, such as folders trusted in Claude Code, for the start's notice.</summary>
    public string? Note { get; init; }
}
