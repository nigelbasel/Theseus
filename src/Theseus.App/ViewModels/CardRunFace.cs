using Theseus.Model.Stopping;
using Theseus.Model.Domain;

namespace Theseus.App.ViewModels;

/// <summary>
/// A board card's Start and Stop as its face and drawer bind them: what the shell's refresh knows of its start and stop,
/// folded into one <see cref="CardRunState"/>, built once per change at the time the refresh last gave.
/// </summary>
/// <param name="title">The card's title now, to name it when its stop overruns.</param>
public sealed class CardRunFace(Func<string> title) : ObservableObject
{
    private SessionLifecycle _lifecycle = SessionLifecycle.NotStarted;
    private bool _isLaunchInFlight;
    private bool _isStopping;
    private DateTimeOffset? _stopAskedUtc;
    private string _stopTooltip = string.Empty;
    private string? _startFailure;
    private DateTimeOffset _now = DateTimeOffset.UtcNow;
    private CardRunState? _state;

    /// <summary>Its session's lifecycle. A session that runs forgets why an earlier start failed.</summary>
    public SessionLifecycle Lifecycle
    {
        get => _lifecycle;
        set
        {
            _lifecycle = value;

            if (value is SessionLifecycle.Running or SessionLifecycle.Idle or SessionLifecycle.NeedsAttention)
            {
                _startFailure = null;
            }

            Rebuild();
        }
    }

    /// <summary>Whether a start was asked for and its tab has not yet reported.</summary>
    public bool IsLaunchInFlight
    {
        get => _isLaunchInFlight;
        set
        {
            _isLaunchInFlight = value;
            Rebuild();
        }
    }

    /// <summary>
    /// Whether a stop is under way for its session, from the moment it is asked until the session exits or the request is
    /// retired, so a stop cannot be asked twice from the card (close-step AC 5).
    /// </summary>
    public bool IsStopping
    {
        get => _isStopping;
        set
        {
            _isStopping = value;
            Rebuild();
        }
    }

    /// <summary>When a stop was asked of its session, by its own Stop or its project's; null when none was.</summary>
    public DateTimeOffset? StopAskedUtc
    {
        get => _stopAskedUtc;
        set
        {
            _stopAskedUtc = value;
            Rebuild();
        }
    }

    /// <summary>How far the stop under way has got, or null when none is: what its stopped project lists it by.</summary>
    public StopStage? StopStage { get; set; }

    /// <summary>Where the stop under way has got to, in the spec's words (close-step AC 6).</summary>
    public string StopTooltip
    {
        get => _stopTooltip;
        set
        {
            if (Set(ref _stopTooltip, value))
            {
                Rebuild();
            }
        }
    }

    /// <summary>Why its last start failed, until it next starts; null when it did not.</summary>
    public string? StartFailure
    {
        get => _startFailure;
        set
        {
            _startFailure = value;
            Rebuild();
        }
    }

    /// <summary>The time the shell's refresh last gave, so a stop that has overrun its limit is said on the next refresh.</summary>
    public DateTimeOffset Now
    {
        get => _now;
        set
        {
            _now = value;
            Rebuild();
        }
    }

    /// <summary>Its run state: what every place showing its Start, Stop, Resume or Let it run reads.</summary>
    public CardRunState State => _state ??= Build();

    /// <summary>"Starting…", "Stopping…", "Stopping: waiting on … to end" or "Failed to start: …"; empty otherwise.</summary>
    public string Line => State.Line;

    /// <summary>Whether it shows its run-state line.</summary>
    public bool ShowsLine => Line.Length > 0;

    /// <summary>Whether its Start shows: no session and none on its way.</summary>
    public bool ShowStart => State.CanStart;

    /// <summary>Whether its Stop shows: its session runs and no stop is under way.</summary>
    public bool ShowStop => State.CanStop;

    /// <summary>Whether its stopping mark shows in place of Stop.</summary>
    public bool ShowStopping => State.Kind == CardRunStateKind.Stopping;

    private CardRunState Build() =>
        new(title(), _lifecycle, _isLaunchInFlight, _stopAskedUtc ?? (_isStopping ? _now : null), _stopTooltip, _startFailure, _now);

    // Every setter rebuilds, as the refresh sets them all each time: only a change in what is shown is raised.
    private void Rebuild()
    {
        CardRunState? shown = _state;
        CardRunState next = Build();
        _state = next;

        if (shown is not null && shown.Kind == next.Kind && shown.Line == next.Line && shown.FailureReason == next.FailureReason)
        {
            return;
        }

        Raise(nameof(State));
        Raise(nameof(Line));
        Raise(nameof(ShowsLine));
        Raise(nameof(ShowStart));
        Raise(nameof(ShowStop));
        Raise(nameof(ShowStopping));
    }
}
