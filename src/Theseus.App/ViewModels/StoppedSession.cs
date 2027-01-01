using Theseus.Model.Stopping;

namespace Theseus.App.ViewModels;

/// <summary>What one press of Stop did about one session, with what it read on the way.</summary>
public sealed record StoppedSession(StopStep Step, StopResult Result)
{
    /// <summary>Whether this press wrote its request.</summary>
    public bool IsRequested { get; init; }

    /// <summary>The request not yet collected, for a session handed one before.</summary>
    public PendingStopRequest? Unread { get; init; }

    /// <summary>The request it was handed before.</summary>
    public PendingStopRequest? Delivered { get; init; }

    /// <summary>When the handover that request asks for was written.</summary>
    public DateTimeOffset? HandoffWritten { get; init; }

    /// <summary>Why it could not be asked.</summary>
    public string? Failure { get; init; }
}
