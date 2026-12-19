using System.Windows.Threading;
using Theseus.App.ViewModels;
using Theseus.Model.Abstractions;
using Theseus.Model.Domain;
using Theseus.Model.Messaging;
using Theseus.Model.Running;
using Theseus.Model.Sessions;

namespace Theseus.App.Services;

/// <summary>
/// Turns what the launcher shims report into card state. Reports arrive on pipe threads, so every
/// one is marshalled onto the dispatcher before it touches a view model.
/// </summary>
public sealed class BoardLaunchEventSink : ILaunchEventSink
{
    private readonly BoardViewModel _board;
    private readonly Dispatcher _dispatcher;
    private readonly IRunLog _runs;
    private readonly ResumePoint _resumes;
    private readonly Dictionary<string, Launched> _ticketsToWorkstreams = new(StringComparer.Ordinal);

    /// <summary>Creates the sink over the board and plans it updates and the log it records endings in.</summary>
    public BoardLaunchEventSink(BoardViewModel board, Dispatcher dispatcher, IRunLog runs, ResumePoint resumes)
    {
        _board = board;
        _dispatcher = dispatcher;
        _runs = runs;
        _resumes = resumes;
    }

    /// <summary>Remembers which workstream and run a ticket belongs to, before the shim redeems it.</summary>
    public void Expect(string ticket, string workstreamKey, Guid runId)
    {
        lock (_ticketsToWorkstreams)
        {
            _ticketsToWorkstreams[ticket] = new Launched(workstreamKey, runId);
        }
    }

    /// <inheritdoc />
    public void ShimConnected(string ticket, int shimProcessId) => Set(ticket, SessionLifecycle.Launching);

    /// <summary>The launches in flight, told each run's end so the card can be started again.</summary>
    public Theseus.Model.Launching.LaunchesInFlight? InFlight { get; set; }

    /// <inheritdoc />
    public void TicketRefused(string ticket, string reason) => Set(ticket, SessionLifecycle.Ghost);

    /// <inheritdoc />
    public void Started(string ticket, StartedPayload payload)
    {
        lock (_ticketsToWorkstreams)
        {
            if (_ticketsToWorkstreams.TryGetValue(ticket, out Launched? found))
            {
                _ticketsToWorkstreams[ticket] = found with { Ran = true };
            }
        }

        Set(ticket, SessionLifecycle.Running);
    }

    /// <summary>
    /// Told, by card and why, when a start that was reported done opened no session, and whether that is certain: a tab
    /// that ran Claude Code may have closed on a session or on a question asked before one.
    /// </summary>
    public Action<string, string, bool>? StartLost { get; set; }

    /// <summary>Told the card, and the ids before and after, of a session that was opened again under another.</summary>
    public Action<string, string, string>? SessionReplaced { get; set; }

    /// <inheritdoc />
    public void TicketLapsed(string ticket, string workstreamKey)
    {
        InFlight?.Ended(ticket);
        End(ticket, null, SessionExitReason.NeverStarted);
        Set(ticket, SessionLifecycle.Ghost);

        lock (_ticketsToWorkstreams)
        {
            _ticketsToWorkstreams.Remove(ticket);
        }

        Lose(workstreamKey, "Windows Terminal opened the tab but never ran the session in it; close that tab and start it again", isCertain: true);
    }

    /// <inheritdoc />
    public void Reminted(string ticket, RemintedPayload payload)
    {
        if (Find(ticket) is { } launched)
        {
            _ = _resumes.Remember(launched.WorkstreamKey, payload.NewSessionId);
            _dispatcher.BeginInvoke(() =>
            {
                _board.RememberSession(launched.WorkstreamKey, payload.NewSessionId);
                SessionReplaced?.Invoke(launched.WorkstreamKey, payload.PreviousSessionId, payload.NewSessionId);
            });
        }
    }

    /// <inheritdoc />
    public void Exited(string ticket, ExitedPayload payload)
    {
        InFlight?.Ended(ticket);
        End(ticket, payload.ExitCode,
            payload.ExitCode == 0 ? SessionExitReason.ClosedCleanly : SessionExitReason.CrashedOrKilled);

        Set(ticket, payload.ExitCode == 0 ? SessionLifecycle.Ended : SessionLifecycle.Ghost);

        if (Find(ticket) is { } launched)
        {
            bool isFailure = payload.ExitCode != 0;
            Lose(launched.WorkstreamKey, isFailure
                    ? $"Claude Code ended with error {payload.ExitCode} after {Math.Max(1, payload.DurationMs / 1000)} s; its tab shows why"
                    : "Claude Code was closed before a session opened in it",
                isCertain: isFailure && payload.DurationMs < RunRecord.StartLimit.TotalMilliseconds);
        }
    }

    /// <summary>
    /// The shim has gone. Where it never reported an exit - a closed tab, a killed process - this is
    /// the last chance to record that the run is over, so an ending is written with no exit code.
    /// </summary>
    public void Disconnected(string ticket)
    {
        InFlight?.Ended(ticket);

        if (Find(ticket) is { Ended: false } launched)
        {
            if (!launched.Ran)
            {
                Set(ticket, SessionLifecycle.Ghost);
            }

            Lose(launched.WorkstreamKey, "its tab closed before a session opened in it", isCertain: !launched.Ran);
        }

        End(ticket, null, SessionExitReason.CrashedOrKilled);

        lock (_ticketsToWorkstreams)
        {
            _ticketsToWorkstreams.Remove(ticket);
        }
    }

    /// <summary>
    /// Records an ending once. The flag spares the log a second line; it is not what makes this
    /// correct, which is that the fold on read keeps the first ending a run is given.
    /// </summary>
    private void End(string ticket, int? exitCode, SessionExitReason reason)
    {
        Launched launched;

        lock (_ticketsToWorkstreams)
        {
            if (!_ticketsToWorkstreams.TryGetValue(ticket, out Launched? found) || found.Ended)
            {
                return;
            }

            launched = found;
            _ticketsToWorkstreams[ticket] = found with { Ended = true };
        }

        _runs.AppendEnd(new RunEnd(launched.RunId, DateTimeOffset.UtcNow, exitCode, reason));
    }

    private void Set(string ticket, SessionLifecycle lifecycle) =>
        Post(ticket, card =>
        {
            card.Lifecycle = lifecycle;
            card.LifecycleSinceUtc = DateTimeOffset.UtcNow;
        });

    private void Lose(string key, string why, bool isCertain) => _dispatcher.BeginInvoke(() => StartLost?.Invoke(key, why, isCertain));

    private Launched? Find(string ticket)
    {
        lock (_ticketsToWorkstreams)
        {
            return _ticketsToWorkstreams.GetValueOrDefault(ticket);
        }
    }

    private void Post(string ticket, Action<WorkstreamCardViewModel> action)
    {
        if (Find(ticket) is not { WorkstreamKey: var key })
        {
            return;
        }

        _dispatcher.BeginInvoke(() =>
        {
            if (_board.Card(key) is { } card)
            {
                action(card);
            }
        });
    }
}
