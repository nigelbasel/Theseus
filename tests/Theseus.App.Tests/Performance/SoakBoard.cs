using System.Diagnostics;
using System.Windows.Threading;

namespace Theseus.Tests.Performance;

/// <summary>
/// A window's thread for a soak run: a dispatcher on its own thread, refreshing a board every few seconds as the real
/// one does (reading off the thread, applying on it), with a heartbeat that records every time the thread did not answer
/// for more than 100 ms.
/// </summary>
internal sealed class SoakBoard : IDisposable
{
    private static readonly TimeSpan Beat = TimeSpan.FromMilliseconds(100);

    private readonly Thread _thread;
    private readonly SoakLatencies _latencies;
    private readonly TaskCompletionSource<Dispatcher> _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private long _lastBeat = Stopwatch.GetTimestamp();

    /// <summary>Starts the thread; <paramref name="refresh"/> is asked for on it every <paramref name="every"/>.</summary>
    public SoakBoard(Func<Task> refresh, TimeSpan every, SoakLatencies latencies)
    {
        _latencies = latencies;
        _thread = new Thread(() => Run(refresh, every)) { IsBackground = true, Name = "Soak board" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        Dispatcher = _started.Task.GetAwaiter().GetResult();
    }

    /// <summary>The board's dispatcher, for work a tool queues on it.</summary>
    public Dispatcher Dispatcher { get; }

    /// <summary>How long since the heartbeat last ran: a board stuck for good shows here, since its late beat never comes.</summary>
    public TimeSpan Silent => Stopwatch.GetElapsedTime(Interlocked.Read(ref _lastBeat));

    /// <inheritdoc />
    public void Dispose()
    {
        Dispatcher.InvokeShutdown();
        _thread.Join(TimeSpan.FromSeconds(30));
    }

    private void Run(Func<Task> refresh, TimeSpan every)
    {
        DispatcherTimer heartbeat = new(DispatcherPriority.Input) { Interval = Beat };
        long last = Stopwatch.GetTimestamp();
        heartbeat.Tick += (_, _) =>
        {
            TimeSpan late = Stopwatch.GetElapsedTime(last) - Beat;
            last = Stopwatch.GetTimestamp();
            Interlocked.Exchange(ref _lastBeat, last);

            if (late > Beat)
            {
                _latencies.Add("window hold", late.TotalMilliseconds);
            }
        };
        DispatcherTimer refreshing = new(DispatcherPriority.Background) { Interval = every };
        refreshing.Tick += async (_, _) =>
        {
            long started = Stopwatch.GetTimestamp();
            await refresh();
            _latencies.Add("board refresh", Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        };
        heartbeat.Start();
        refreshing.Start();
        _started.SetResult(Dispatcher.CurrentDispatcher);
        Dispatcher.Run();
    }
}
