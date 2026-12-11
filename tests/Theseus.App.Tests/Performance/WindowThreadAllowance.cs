using System.Diagnostics;

namespace Theseus.Tests.Performance;

/// <summary>
/// How long one press may hold the window's thread, at the speed that thread is running now. A thread moves between fast
/// and slow cores and shares them with other programs, so the calibration is run on it just before and just after.
/// </summary>
internal sealed class WindowThreadAllowance
{
    private const double BudgetMilliseconds = 100;
    private const int CalibrationRuns = 3;

    private readonly Measure _calibration = PerformanceMeasures.Calibration();
    private readonly double _baseline;

    public WindowThreadAllowance()
    {
        double warmed = Timing.Of(_calibration, 1).Fastest;
        _baseline = BudgetFile.Read()?.CalibrationMilliseconds ?? warmed;
    }

    /// <summary>Times a press, and how long it was allowed: by the faster of the two calibrations.</summary>
    public HeldPress Time(Action press)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        int coreBefore = Thread.GetCurrentProcessorId();
        double before = Calibrate();
        Stopwatch held = Stopwatch.StartNew();
        press();
        double took = held.Elapsed.TotalMilliseconds;
        double slowness = Math.Min(before, Calibrate()) / _baseline;

        return new HeldPress(took, BudgetMilliseconds * Math.Max(1, slowness), coreBefore, Thread.GetCurrentProcessorId());
    }

    private double Calibrate()
    {
        double fastest = double.MaxValue;

        for (int run = 0; run < CalibrationRuns; run++)
        {
            Stopwatch took = Stopwatch.StartNew();
            _calibration.Run();
            fastest = Math.Min(fastest, took.Elapsed.TotalMilliseconds);
        }

        return fastest;
    }
}
