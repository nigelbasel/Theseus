using System.Windows.Threading;

namespace Theseus.App.ViewModels;

/// <summary>
/// The looks at the duties: on a timer for as long as there are duties, and whenever one is asked for. Once stopped,
/// nothing outlives the shell that started it.
/// </summary>
/// <param name="every">The time between two looks of the timer.</param>
/// <param name="openSessions">The board's open sessions.</param>
/// <param name="read">Reads what waits for sessions, off the window's thread.</param>
/// <param name="look">Looks at the duties, on the window's thread.</param>
/// <param name="background">Runs a reading in the background, and what it returns on the window's thread.</param>
internal sealed class DutyLooks(TimeSpan every, Func<IReadOnlyList<string>> openSessions, Func<IReadOnlyList<string>, DutyWaits> read,
    Action<DutyWaits> look, Func<Func<Action>, Task> background)
{
    private DispatcherTimer? _timer;
    private Task _ticked = Task.CompletedTask;
    private int _taken;

    public bool IsLooking => _timer is { IsEnabled: true };

    public bool Start()
    {
        if (_timer is not null)
        {
            return false;
        }

        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = every };
        _timer.Tick += (_, _) => _ticked = _ticked.IsCompleted ? InBackground() : _ticked;
        _timer.Start();

        return true;
    }

    public void Stop()
    {
        _timer?.Stop();
        _timer = null;
    }

    /// <summary>One look, its files read in the background; ends once the duties have been looked at.</summary>
    public async Task InBackground()
    {
        bool isStale;

        do
        {
            isStale = false;
            await background(Reading(() => isStale = true));
        }
        while (isStale);
    }

    /// <summary>A reading, and the look it ends in, or <paramref name="stale"/> when another look was taken meanwhile.</summary>
    public Func<Action> Reading(Action? stale = null)
    {
        int taken = _taken;
        IReadOnlyList<string> sessions = openSessions();

        return () =>
        {
            DutyWaits waits = read(sessions);

            return () =>
            {
                // What was read before another look does not show the instructions that look left, and would count them as taken up.
                if (taken != _taken)
                {
                    stale?.Invoke();

                    return;
                }

                _taken++;
                look(waits);
            };
        };
    }
}
