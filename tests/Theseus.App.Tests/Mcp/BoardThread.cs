using System.Windows.Threading;

namespace Theseus.Tests.Mcp;

/// <summary>A board's thread for a test: a dispatcher of its own, which the test can keep busy.</summary>
internal sealed class BoardThread : IDisposable
{
    private readonly Thread _thread;

    public BoardThread()
    {
        TaskCompletionSource<Dispatcher> started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _thread = new Thread(() =>
        {
            started.SetResult(Dispatcher.CurrentDispatcher);
            Dispatcher.Run();
        }) { IsBackground = true, Name = "Test board" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        Dispatcher = started.Task.GetAwaiter().GetResult();
    }

    public Dispatcher Dispatcher { get; }

    /// <summary>Keeps the board busy until <paramref name="free"/> is set.</summary>
    public void BusyUntil(ManualResetEventSlim free) => Dispatcher.BeginInvoke(() => free.Wait());

    public void Dispose()
    {
        Dispatcher.InvokeShutdown();
        _thread.Join(TimeSpan.FromSeconds(10));
    }
}
