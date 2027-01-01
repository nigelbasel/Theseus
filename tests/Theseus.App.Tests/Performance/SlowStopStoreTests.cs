using System.Diagnostics;
using Theseus.Model.Diagnostics;

namespace Theseus.Tests.Performance;

/// <summary>
/// The window never freezes while the stop requests are slow to read: they and the settings are read in the background,
/// over a board shaped as one is after weeks of projects, and only what was read is applied on the window's thread.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SlowStopStoreTests
{
    private const double BudgetMilliseconds = 100;
    private static readonly TimeSpan ReadTakes = TimeSpan.FromMilliseconds(150);

    private SyntheticDataFolder _fixture = null!;
    private StagedShell _shell = null!;
    private SlowStopRequests _stops = null!;
    private double _allowed;

    [OneTimeSetUp]
    public void Build()
    {
        _fixture = SyntheticDataFolder.CreateWithVerifiers();
        _shell = new StagedShell(_fixture.Paths);
        _shell.Shell.ReadOffThread = (_, read) => Task.Run(read);

        foreach (string session in _fixture.LiveKeys.Select(SyntheticDataFolder.SessionOf))
        {
            _shell.Fixture.Live(session, "idle", _shell.Fixture.Clock.UtcNow.AddMinutes(-5));
        }

        _stops = new SlowStopRequests(_shell.Fixture.Stores.StopRequests, ReadTakes, Environment.CurrentManagedThreadId);
        _shell.Fixture.Stores.StopRequests = _stops;
        RunABackgroundPass();
        _allowed = Allowed();
    }

    [OneTimeTearDown]
    public void Finish()
    {
        _shell.Dispose();
        _fixture.Dispose();
    }

    [Test]
    public void ABackgroundRefresh_ReadsNoStopRequest_OnTheWindowsThread()
    {
        _stops.ReadOnWatched.Clear();

        RunABackgroundPass();

        Assert.That(_stops.ReadOnWatched, Is.Empty);
    }

    [Test]
    public void EveryStepOfABackgroundRefresh_HoldsTheWindowsThread_NoLongerThanTheBudget()
    {
        RecordingStepLog log = new();
        _shell.Shell.Steps = new StepTimer(TimeProvider.System, log);

        for (int pass = 0; pass < 3; pass++)
        {
            RunABackgroundPass();
        }

        List<StepTime> fastest = [.. log.Steps.SelectMany(each => each).GroupBy(step => step.Name).Select(group => group.MinBy(step => step.Took)!)];

        Assert.That(fastest.Where(step => !step.Name.EndsWith(" (read)", StringComparison.Ordinal) && step.Name != "on the window's thread"
                && step.Took.TotalMilliseconds > _allowed)
            .Select(step => $"{step.Name} {step.Took.TotalMilliseconds:0} ms"),
            Is.Empty, $"each step may hold the window's thread for {_allowed:0} ms");
    }

    [Test]
    public void ACommandsRefresh_GivesTheWindowBack_WithinTheBudget()
    {
        double fastest = double.MaxValue;

        for (int press = 0; press < 3; press++)
        {
            Stopwatch held = Stopwatch.StartNew();
            _shell.Window.Run(_shell.Shell.Refresh);
            fastest = Math.Min(fastest, held.Elapsed.TotalMilliseconds);
            RunABackgroundPass();
        }

        Assert.That(fastest, Is.LessThanOrEqualTo(_allowed));
    }

    private void RunABackgroundPass()
    {
        _shell.Window.RunToEnd(() => _shell.Shell.Reconcile.RunInBackground());
        _shell.Settle();
    }

    private static double Allowed()
    {
        BudgetFile? baseline = BudgetFile.Read();
        double here = Timing.Of(PerformanceMeasures.Calibration(), 9).Fastest;

        return baseline is null
            ? BudgetMilliseconds
            : WindowThreadAllowance.Allowed(BudgetMilliseconds, here, baseline.CalibrationMilliseconds, baseline.IsThisMachine);
    }
}
