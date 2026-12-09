using System.Diagnostics;
using System.Windows.Threading;
using Theseus.Model.Abstractions;
using Theseus.Model.Domain;
using Theseus.Model.Launching;
using Theseus.Model.Running;
using Theseus.Model.Settings;

namespace Theseus.Tests.Performance;

/// <summary>
/// Headless runs as the app drives them: submitted on the board's thread, and the runner ticked there every two seconds.
/// Their children take turns: one never reads its stdin, one is slow to start, one behaves and ends after a while.
/// </summary>
internal sealed class SoakHeadless : IDisposable
{
    private static readonly TimeSpan TickEvery = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan BehavedFor = TimeSpan.FromSeconds(10);

    private readonly ManualResetEventSlim _over = new(false);
    private readonly Dispatcher _board;
    private readonly SoakLatencies _latencies;
    private readonly HeadlessRunner _runner;
    private readonly TimeSpan _slowStart;
    private DispatcherTimer? _ticking;
    private int _started;

    public SoakHeadless(Dispatcher board, string folder, SoakLatencies latencies, TimeSpan slowStart)
    {
        _board = board;
        _latencies = latencies;
        _slowStart = slowStart;
        TheseusSettings settings = TheseusSettings.Default with { MaxHeadlessRuns = 4 };
        _runner = new HeadlessRunner(new RunLedger(Path.Combine(folder, "soak-run-ledger.jsonl")), () => settings, new SystemClock(),
            Child, Path.Combine(folder, "soak-runs"), TimeZoneInfo.Utc)
        {
            Heads = _ => new Dictionary<string, string>(),
        };
        _board.Invoke(() =>
        {
            _ticking = new DispatcherTimer(TickEvery, DispatcherPriority.Background, (_, _) =>
            {
                long began = Stopwatch.GetTimestamp();
                _runner.Tick();
                _latencies.Add("headless tick", Stopwatch.GetElapsedTime(began).TotalMilliseconds);
            }, _board);
        });
    }

    /// <summary>Submits one run on the board's thread, as a start from the board does, timing how long the board is held.</summary>
    public async Task SubmitAsync(int run)
    {
        string key = $"soak-headless-{run}";
        Workstream card = new(key, key, "#208DD7", false, Path.GetTempPath(), [], "Carry on.", 0, "New", false, false, false, null, [], null,
            DateTimeOffset.UtcNow);
        HeadlessSubmission submission = new(card,
            new LaunchSpec($"soak-session-{run}", LaunchMode.FirstRun, "claude.exe", Path.GetTempPath(), key, "Read your brief.", []),
            RunReason.Owner, "Write your handoff and stop.");

        await _board.InvokeAsync(() =>
        {
            long began = Stopwatch.GetTimestamp();
            _runner.Submit(submission);
            _latencies.Add("headless submit", Stopwatch.GetElapsedTime(began).TotalMilliseconds);
        });
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _over.Set();
        _board.Invoke(() => _ticking?.Stop());
        _over.Dispose();
    }

    private IHeadlessProcess Child(ProcessStartRequest request, Action<string> line, Action<int> exited)
    {
        int turn = Interlocked.Increment(ref _started);

        if (turn % 3 == 2)
        {
            Thread.Sleep(_slowStart);
        }

        SoakChild child = new(10_000 + turn, neverReads: turn % 3 == 1, _over);

        if (turn % 3 != 1)
        {
            _ = Task.Delay(BehavedFor).ContinueWith(_ => exited(0), TaskScheduler.Default);
        }

        return child;
    }
}
