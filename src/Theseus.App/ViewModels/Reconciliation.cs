using System.Diagnostics;
using Theseus.Model.Diagnostics;

namespace Theseus.App.ViewModels;

/// <summary>
/// Runs the refresh's steps in order, each timed. <see cref="Run"/> runs a whole pass on the calling thread, for a
/// command that reads the board straight after. <see cref="RunInBackground"/> does each reading step's reading off the
/// window's thread, so the window answers while the files are read. A pass asked for while one is running is never
/// nested inside it: the asks merge into one more pass, run as soon as the current one ends, and each ask is answered
/// when that pass has applied, so a command that awaits it sees what it changed.
/// </summary>
public sealed class Reconciliation
{
    private const string BackgroundPass = "Background refresh";

    private readonly IReadOnlyList<IReconcileStep> _steps;
    private readonly Func<StepTimer> _timer;
    private readonly Func<BusyScope, Func<Action>, Task<Action>> _offThread;
    private bool _running;
    private bool _again;
    private bool _againProjectionOnly;
    private bool _inBackground;
    private bool _againInBackground;
    private int _generation;
    private long _lastBackgroundEnded;
    private TaskCompletionSource? _nextPass;
    private TaskCompletionSource? _changed;

    /// <summary>Runs <paramref name="steps"/> in the order given, timed by whichever timer <paramref name="timer"/> gives at the time.</summary>
    /// <param name="steps">The steps.</param>
    /// <param name="timer">The timer at the time of each pass.</param>
    /// <param name="offThread">Runs a reading away from the window's thread; null runs it in place.</param>
    public Reconciliation(IReadOnlyList<IReconcileStep> steps, Func<StepTimer> timer, Func<BusyScope, Func<Action>, Task<Action>>? offThread = null)
    {
        _steps = steps;
        _timer = timer;
        _offThread = offThread ?? ((_, read) => Task.FromResult(read()));
    }

    /// <summary>
    /// The least time between the end of one background pass and the start of the next: none normally, longer while the
    /// machine is under pressure, so asks made meanwhile merge into one pass instead of each reading the files again. An
    /// ask after a change, as a command's is, does not wait it out.
    /// </summary>
    public Func<TimeSpan> Gap { get; set; } = () => TimeSpan.Zero;

    /// <summary>Names a step's reading on screen while it runs in the background, until disposed. Unset, nothing is shown.</summary>
    public Func<string, BusyScope> ShowReading { get; set; } = _ => BusyScope.Unshown;

    /// <summary>The steps, in the order they run.</summary>
    public IReadOnlyList<IReconcileStep> Steps => _steps;

    /// <summary>Whether a background pass is under way.</summary>
    public bool IsReadingInBackground => _inBackground;

    /// <summary>Every step that is due, here and now: reads, writes and projection.</summary>
    public void Run()
    {
        if (_inBackground && !_running)
        {
            _generation++;
        }

        Pass("Refresh", projectionOnly: false);
    }

    /// <summary>Only the projection steps, so what is already read is drawn again without touching a file.</summary>
    public void Rebuild() => Pass("Rebuild", projectionOnly: true);

    /// <summary>
    /// Every step that is due, with each reading done off the window's thread. Asks made while one runs make one more,
    /// after it, and are answered when it has applied. A pass run in place meanwhile makes this one stop, since what it
    /// read is older.
    /// </summary>
    /// <param name="afterAChange">
    /// Whether the asker has just changed what the steps read, as a command has, so a reading under way is older and is
    /// dropped. A watcher's ask is not, so a stream of them never keeps a pass from finishing.
    /// </param>
    public Task RunInBackground(bool afterAChange = false)
    {
        if (_running)
        {
            _againProjectionOnly = false;
            _again = true;

            return Task.CompletedTask;
        }

        if (_inBackground)
        {
            _againInBackground = true;

            if (afterAChange)
            {
                _generation++;
                _changed?.TrySetResult();
            }

            return (_nextPass ??= new TaskCompletionSource()).Task;
        }

        return BackgroundPassesAsync();
    }

    private async Task BackgroundPassesAsync()
    {
        _inBackground = true;

        try
        {
            do
            {
                if (_lastBackgroundEnded != 0 && Gap() - Stopwatch.GetElapsedTime(_lastBackgroundEnded) is { Ticks: > 0 } wait)
                {
                    _changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    await Task.WhenAny(Task.Delay(wait), _changed.Task);
                    _changed = null;
                }

                _againInBackground = false;
                TaskCompletionSource? answered = _nextPass;
                _nextPass = null;

                try
                {
                    await BackgroundPassAsync(_generation);
                }
                finally
                {
                    _lastBackgroundEnded = Stopwatch.GetTimestamp();
                    answered?.TrySetResult();
                }
            }
            while (_againInBackground);
        }
        finally
        {
            _inBackground = false;
            _nextPass?.TrySetResult();
            _nextPass = null;
        }
    }

    private async Task BackgroundPassAsync(int generation)
    {
        StepTimer timer = _timer();
        Stopwatch total = Stopwatch.StartNew();
        TimeSpan onTheWindow = TimeSpan.Zero;
        List<StepTime> times = [];

        foreach (IReconcileStep step in _steps)
        {
            if (generation != _generation)
            {
                return;
            }

            if (!step.IsDue)
            {
                continue;
            }

            Stopwatch window = Stopwatch.StartNew();

            if (step is IReadingStep reading)
            {
                Func<Action> read = InStep(reading.Prepare);
                window.Stop();
                Stopwatch off = Stopwatch.StartNew();
                Action apply;

                using (BusyScope shown = ShowReading(step.Name))
                {
                    apply = await _offThread(shown, read);
                }

                times.Add(new StepTime($"{step.Name} (read)", off.Elapsed));

                if (generation != _generation)
                {
                    return;
                }

                window.Start();
                InStep(() => timer.Time(step.Name, apply));
            }
            else
            {
                InStep(() => timer.Time(step.Name, step.Run));
            }

            onTheWindow += window.Elapsed;
            times.Add(new StepTime(step.Name, window.Elapsed));
        }

        times.Add(new StepTime("on the window's thread", onTheWindow));
        timer.Report(BackgroundPass, total.Elapsed, times);

        if (_again)
        {
            _again = false;
            _againInBackground = true;
        }
    }

    private void InStep(Action action) => InStep(() =>
    {
        action();

        return true;
    });

    private T InStep<T>(Func<T> action)
    {
        _running = true;

        try
        {
            return action();
        }
        finally
        {
            _running = false;
        }
    }

    private void Pass(string name, bool projectionOnly)
    {
        if (_running)
        {
            _againProjectionOnly = _again ? _againProjectionOnly && projectionOnly : projectionOnly;
            _again = true;

            return;
        }

        _running = true;
        bool onlyProjection = projectionOnly;
        string passName = name;

        try
        {
            do
            {
                _again = false;
                StepTimer timer = _timer();
                timer.Pass(passName, () =>
                {
                    foreach (IReconcileStep step in _steps)
                    {
                        if ((!onlyProjection || step.IsProjection) && step.IsDue)
                        {
                            timer.Time(step.Name, step.Run);
                        }
                    }
                });

                onlyProjection = _againProjectionOnly;
                passName = onlyProjection ? "Rebuild" : "Refresh";
            }
            while (_again);
        }
        finally
        {
            _running = false;
        }
    }
}
