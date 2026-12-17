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

    // A machine other than the one that recorded budgets.json, such as a CI runner, can be slow where the calibration
    // does not reach (fewer cores, a slower disk, a busy host), so there only a slowdown this many times over fails.
    private const double ElsewhereSlack = 5;

    private readonly Measure _calibration = PerformanceMeasures.Calibration();
    private readonly double _baseline;
    private readonly bool _isThisMachine;

    public WindowThreadAllowance()
    {
        double warmed = Timing.Of(_calibration, 1).Fastest;
        BudgetFile? recorded = BudgetFile.Read();
        _baseline = recorded?.CalibrationMilliseconds ?? warmed;
        _isThisMachine = recorded?.IsThisMachine ?? true;
    }

    /// <summary>
    /// How long the window's thread may be held: the budget, as much longer as the calibration now is slower than when
    /// budgets.json was recorded, and wider still on another machine. A faster calibration never tightens it.
    /// </summary>
    public static double Allowed(double budget, double calibration, double baseline, bool isThisMachine) =>
        budget * Math.Max(1, calibration / baseline) * (isThisMachine ? 1 : ElsewhereSlack);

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

        return new HeldPress(took, Allowed(BudgetMilliseconds, Math.Min(before, Calibrate()), _baseline, _isThisMachine),
            coreBefore, Thread.GetCurrentProcessorId());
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
