namespace Theseus.Tests.Performance;

/// <summary>
/// How long a press may hold the window's thread follows the machine: a slower calibration widens the limit, a faster one
/// never narrows it, and on a machine other than the one that recorded the baseline only a big slowdown fails.
/// </summary>
[TestFixture]
public class WindowThreadAllowanceTests
{
    [Test]
    public void ACalibrationTwiceAsSlow_AllowsTwiceAsLong()
    {
        Assert.That(WindowThreadAllowance.Allowed(100, calibration: 12, baseline: 6, isThisMachine: true), Is.EqualTo(200));
    }

    [Test]
    public void AFasterCalibration_NeverNarrowsTheLimit()
    {
        Assert.That(WindowThreadAllowance.Allowed(100, calibration: 3, baseline: 6, isThisMachine: true), Is.EqualTo(100));
    }

    [Test]
    public void OnAnotherMachine_OnlyASlowdownFiveTimesOverFails()
    {
        Assert.That((WindowThreadAllowance.Allowed(100, 6, 6, isThisMachine: false), WindowThreadAllowance.Allowed(100, 12, 6, isThisMachine: false)),
            Is.EqualTo((500.0, 1000.0)));
    }

    [Test]
    public void ThePressesThatFailedOnAGitHubRunner_AreWithinTheLimitThere()
    {
        double allowed = WindowThreadAllowance.Allowed(100, calibration: 6.5, baseline: 6.087, isThisMachine: false);

        Assert.That(new[] { 194.0, 215.0, 122.0, 119.0 }.Select(held => new HeldPress(held, allowed, 0, 0).IsWithinBudget), Is.All.True);
    }
}
