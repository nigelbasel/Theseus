using System.Diagnostics;

namespace Theseus.Tests.Performance;

/// <summary>
/// The control: a thread of its own, neither the board's nor the pool's, that wakes every 100 ms and records how late it
/// woke. When it is late at the same moment as the board, the process or the machine stalled, not the board.
/// </summary>
internal sealed class SoakStallWatch : IDisposable
{
    private static readonly TimeSpan Beat = TimeSpan.FromMilliseconds(100);

    private readonly Thread _thread;
    private readonly SoakLatencies _latencies;
    private volatile bool _stopping;

    public SoakStallWatch(SoakLatencies latencies)
    {
        _latencies = latencies;
        _thread = new Thread(Watch) { IsBackground = true, Name = "Soak stall watch", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    public void Dispose()
    {
        _stopping = true;
        _thread.Join(TimeSpan.FromSeconds(5));
    }

    private void Watch()
    {
        while (!_stopping)
        {
            long before = Stopwatch.GetTimestamp();
            Thread.Sleep(Beat);
            TimeSpan late = Stopwatch.GetElapsedTime(before) - Beat;

            if (late > Beat)
            {
                _latencies.Add("process stall", late.TotalMilliseconds);
            }
        }
    }
}
