namespace Theseus.Model.Domain;

/// <summary>
/// One card's run state, the single answer every place that shows its Start, Stop, Resume or Let it run reads: while a
/// start or a stop is under way the action under way is not offered again and the opposite is off until it ends.
/// Stopping lasts until the session's process has gone, not until it was asked; one that overruns its time is named.
/// Starting lasts until the session runs or its start fails, and a failure is named.
/// </summary>
public sealed class CardRunState
{
    /// <summary>How long a stop may take before the card names the session it waits on.</summary>
    public static readonly TimeSpan StopLimit = TimeSpan.FromMinutes(10);

    private readonly string _title;
    private readonly string? _stopDetail;
    private readonly bool _overrun;

    /// <summary>Works out a card's run state.</summary>
    /// <param name="title">The card's title, to name it when its stop overruns.</param>
    /// <param name="lifecycle">Its session's lifecycle.</param>
    /// <param name="launchInFlight">Whether a start was asked for and its tab has not yet reported.</param>
    /// <param name="stopAskedUtc">When a stop was asked of its session, by the card's own Stop or its project's; null when none was.</param>
    /// <param name="stopDetail">How far the stop has got, such as "handover written"; null says nothing more.</param>
    /// <param name="startFailure">Why its last start failed, or null.</param>
    /// <param name="nowUtc">The time now.</param>
    public CardRunState(string title, SessionLifecycle lifecycle, bool launchInFlight, DateTimeOffset? stopAskedUtc, string? stopDetail,
        string? startFailure, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(title);

        _title = title;
        bool live = lifecycle is SessionLifecycle.Running or SessionLifecycle.Idle or SessionLifecycle.NeedsAttention;

        Kind = lifecycle == SessionLifecycle.Launching || (launchInFlight && !live) ? CardRunStateKind.Starting
            : live && stopAskedUtc is not null ? CardRunStateKind.Stopping
            : live ? CardRunStateKind.Running
            : startFailure is not null && lifecycle is SessionLifecycle.Ghost or SessionLifecycle.NotStarted ? CardRunStateKind.FailedToStart
            : CardRunStateKind.Stopped;
        FailureReason = Kind == CardRunStateKind.FailedToStart ? startFailure : null;
        _stopDetail = string.IsNullOrWhiteSpace(stopDetail) ? null : stopDetail.Trim();
        _overrun = Kind == CardRunStateKind.Stopping && nowUtc - stopAskedUtc!.Value > StopLimit;
    }

    /// <summary>Which state.</summary>
    public CardRunStateKind Kind { get; }

    /// <summary>Why its start failed, while it shows Failed to start.</summary>
    public string? FailureReason { get; }

    /// <summary>Whether a start or a stop is under way.</summary>
    public bool IsChanging => Kind is CardRunStateKind.Starting or CardRunStateKind.Stopping;

    /// <summary>Whether Start, Resume or Let it run is offered: only with no session and none on its way.</summary>
    public bool CanStart => Kind is CardRunStateKind.Stopped or CardRunStateKind.FailedToStart;

    /// <summary>Whether Stop is offered: only while it runs and no stop is under way.</summary>
    public bool CanStop => Kind == CardRunStateKind.Running;

    /// <summary>What the card says while it changes or after its start failed; empty otherwise.</summary>
    public string Line => Kind switch
    {
        CardRunStateKind.Starting => "Starting…",
        CardRunStateKind.Stopping when _overrun => $"Stopping: waiting on {_title} to end",
        CardRunStateKind.Stopping => _stopDetail is null ? "Stopping…" : $"Stopping… {_stopDetail}",
        CardRunStateKind.FailedToStart => $"Failed to start: {FailureReason}",
        _ => string.Empty,
    };

    /// <summary>Why Start is off, said where it was pressed; null when it is offered.</summary>
    public string? WhyNoStart => Kind switch
    {
        CardRunStateKind.Starting => $"{_title} is starting: wait for it to run or fail",
        CardRunStateKind.Running => $"{_title} is running",
        CardRunStateKind.Stopping => $"{_title} is stopping: Start is offered once its session has ended",
        _ => null,
    };

    /// <summary>Why Stop is off, said where it was pressed; null when it is offered.</summary>
    public string? WhyNoStop => Kind switch
    {
        CardRunStateKind.Starting => $"{_title} is starting: Stop is offered once it runs",
        CardRunStateKind.Stopping => $"{_title} is already stopping",
        CardRunStateKind.Running => null,
        _ => $"{_title} has no session to stop",
    };
}
