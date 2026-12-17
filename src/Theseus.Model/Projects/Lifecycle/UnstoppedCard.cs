using Theseus.Model.Domain;
using Theseus.Model.Stopping;

namespace Theseus.Model.Projects;

/// <summary>A card of a stopped or stopping project, as its project lists it while its session has not yet ended.</summary>
/// <param name="Lifecycle">What its session is doing.</param>
/// <param name="Stage">How far its stop has got, or null when none is under way.</param>
public sealed record UnstoppedCard(string Key, string Title, SessionLifecycle Lifecycle, StopStage? Stage)
{
    /// <summary>Why it has not stopped yet, in one line; null when it has no session to end, so it is not listed.</summary>
    public string? Why => (Lifecycle, Stage) switch
    {
        (SessionLifecycle.Launching, _) => "Still opening: it is asked to stop once its session has registered.",
        (not (SessionLifecycle.Running or SessionLifecycle.Idle or SessionLifecycle.NeedsAttention), _) => null,
        (_, null) => "Not asked to stop yet.",
        (SessionLifecycle.Running, StopStage.Asked) => "Working: it stops when its turn ends.",
        (SessionLifecycle.Idle, StopStage.Asked) => "Idle: asked to stop, and not yet woken to take it.",
        (SessionLifecycle.NeedsAttention, StopStage.Asked) => "Waiting for an answer: Stop now cuts the wait short.",
        (_, StopStage.ExitFailed) => "Handed over, but it did not close.",
        _ => "Writing its handover: it closes once it has.",
    };

    /// <summary>Whether Stop now can act on it: not while its session is still opening, when there is nothing to ask yet.</summary>
    public bool CanStopNow => Lifecycle != SessionLifecycle.Launching;
}
