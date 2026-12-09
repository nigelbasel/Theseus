using System.Diagnostics;
using System.Reflection;
using System.Windows.Threading;

namespace Theseus.Tests.Performance;

/// <summary>
/// A window's thread for a soak run: a dispatcher on its own thread, refreshing a board every few seconds as the real
/// one does (reading off the thread, applying on it). Every operation the thread runs is timed, and one that holds it
/// past the window's budget is recorded with what it was: the board step it applied, or the code it ran.
/// </summary>
internal sealed class SoakBoard : IDisposable
{
    /// <summary>How long one operation may hold the window's thread.</summary>
    public static readonly TimeSpan Budget = TimeSpan.FromMilliseconds(100);

    private static readonly TimeSpan Beat = TimeSpan.FromMilliseconds(100);
    private static readonly FieldInfo? MethodOf = typeof(DispatcherOperation).GetField("_method", BindingFlags.Instance | BindingFlags.NonPublic);

    private readonly Thread _thread;
    private readonly SoakLatencies _latencies;
    private readonly TaskCompletionSource<Dispatcher> _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private long _lastBeat = Stopwatch.GetTimestamp();
    private long _operationStarted;
    private string? _stepRead;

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

    /// <summary>How long since the heartbeat last ran: a board stuck for good shows here, since its operation never ends.</summary>
    public TimeSpan Silent => Stopwatch.GetElapsedTime(Interlocked.Read(ref _lastBeat));

    /// <summary>
    /// Marks a board step's reading, as <c>Reconciliation.ShowReading</c> does: the operation that ends it applies the
    /// step on this thread, so a hold there is named for the step.
    /// </summary>
    public IDisposable Reading(string step) => new StepReading(this, step);

    /// <inheritdoc />
    public void Dispose()
    {
        Dispatcher.InvokeShutdown();
        _thread.Join(TimeSpan.FromSeconds(30));
    }

    private static string Named(DispatcherOperation operation)
    {
        if (MethodOf?.GetValue(operation) is not Delegate method)
        {
            return operation.Priority.ToString();
        }

        Delegate inner = method.Target is Delegate wrapped ? wrapped : method;
        Type? type = inner.Method.DeclaringType;

        while (type?.DeclaringType is { } outer && type.Name.StartsWith('<'))
        {
            type = outer;
        }

        return $"{type?.Name ?? "?"}.{inner.Method.Name}";
    }

    private void Run(Func<Task> refresh, TimeSpan every)
    {
        Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        dispatcher.Hooks.OperationStarted += (_, _) =>
        {
            _operationStarted = Stopwatch.GetTimestamp();
            _stepRead = null;
        };
        dispatcher.Hooks.OperationCompleted += (_, args) => Ended(args.Operation);
        dispatcher.Hooks.OperationAborted += (_, args) => Ended(args.Operation);
        DispatcherTimer heartbeat = new(DispatcherPriority.Input) { Interval = Beat };
        heartbeat.Tick += (_, _) => Interlocked.Exchange(ref _lastBeat, Stopwatch.GetTimestamp());
        DispatcherTimer refreshing = new(DispatcherPriority.Background) { Interval = every };
        refreshing.Tick += async (_, _) =>
        {
            long started = Stopwatch.GetTimestamp();
            await refresh();
            _latencies.Add("board refresh", Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        };
        heartbeat.Start();
        refreshing.Start();
        _started.SetResult(dispatcher);
        Dispatcher.Run();
    }

    private void Ended(DispatcherOperation operation)
    {
        if (_operationStarted == 0)
        {
            return;
        }

        TimeSpan held = Stopwatch.GetElapsedTime(_operationStarted);
        _operationStarted = 0;

        if (held > Budget)
        {
            _latencies.Add("window hold", held.TotalMilliseconds);
            _latencies.Add($"held by {(_stepRead is { } step ? $"apply {step}" : Named(operation))}", held.TotalMilliseconds);
        }
    }

    private sealed class StepReading(SoakBoard board, string step) : IDisposable
    {
        public void Dispose() => board._stepRead = step;
    }
}
