using System.Diagnostics;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Performance;

/// <summary>
/// The test's thread as the shell's window thread. What is awaited on it resumes on it, as WPF's dispatcher makes it;
/// without that, a read done off the thread is applied on a pool thread while the test is changing the same board.
/// </summary>
internal sealed class StandInWindow(ShellFixture.QueuedDispatcher dispatcher)
{
    private static readonly TimeSpan TimeLimit = TimeSpan.FromMinutes(2);

    /// <summary>Runs work as a command on the window would.</summary>
    public void Run(Action work)
    {
        SynchronizationContext? before = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new ResumingContext(dispatcher));

        try
        {
            work();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(before);
        }
    }

    /// <summary>Runs work to its end, running what it posts to the window meanwhile.</summary>
    public void RunToEnd(Func<Task> work) => Run(() =>
    {
        Task running = work();
        Stopwatch waited = Stopwatch.StartNew();

        while (!running.IsCompleted)
        {
            if (waited.Elapsed > TimeLimit)
            {
                throw new TimeoutException($"The work had not ended after {TimeLimit}.");
            }

            if (dispatcher.RunAll() == 0)
            {
                Thread.Sleep(1);
            }
        }

        running.GetAwaiter().GetResult();
    });

    /// <summary>Runs what is posted to the window until nothing has been for <paramref name="quietFor"/>.</summary>
    public void Settle(TimeSpan quietFor) => Run(() =>
    {
        Stopwatch quiet = Stopwatch.StartNew();

        while (quiet.Elapsed < quietFor)
        {
            if (dispatcher.RunAll() > 0)
            {
                quiet.Restart();
            }

            Thread.Sleep(20);
        }
    });

    private sealed class ResumingContext(ShellFixture.QueuedDispatcher dispatcher) : SynchronizationContext
    {
        public override void Post(SendOrPostCallback callback, object? state) => dispatcher.Post(() => callback(state));

        public override SynchronizationContext CreateCopy() => new ResumingContext(dispatcher);
    }
}
