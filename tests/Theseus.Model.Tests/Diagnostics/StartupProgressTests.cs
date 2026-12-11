using Theseus.Model.Diagnostics;

namespace Theseus.Tests.Diagnostics;

[TestFixture]
public class StartupProgressTests
{
    private ManualClock _clock = null!;

    [SetUp]
    public void SetUp() => _clock = new ManualClock();

    private StartupProgress Progress() => new(_clock, ["Reading your settings…", "Opening the board…"]);

    [Test]
    public void TheSplash_NamesTheStep_AndHowFarThroughItIs()
    {
        StartupProgress progress = Progress();

        Assert.That(progress.Place, Is.Empty);

        progress.Doing("Reading your settings…");
        Assert.That((progress.Line, progress.Place), Is.EqualTo(("Reading your settings…", "Step 1 of 2")));

        progress.Doing("Opening the board…");
        Assert.That((progress.Line, progress.Place), Is.EqualTo(("Opening the board…", "Step 2 of 2")));
    }

    [Test]
    public void ASlowStep_WhoseUsualTimeIsNotKnown_IsNotCalledSlow()
    {
        StartupProgress progress = Progress();
        progress.Doing("Opening the board…");
        _clock.Advance(TimeSpan.FromMinutes(1));

        Assert.That(progress.Waiting, Is.Empty);
    }

    [Test]
    public void AStepThatUsuallyTakesLong_IsNotCalledSlow_UntilItIsSlowerThanUsual()
    {
        StartupProgress progress = Progress();
        progress.Usual = new Dictionary<string, TimeSpan> { ["Opening the board…"] = TimeSpan.FromSeconds(20) };
        _clock.Advance(TimeSpan.FromMinutes(1));
        progress.Doing("Opening the board…");
        _clock.Advance(TimeSpan.FromSeconds(31));

        Assert.That(progress.Waiting, Is.Empty);

        _clock.Advance(TimeSpan.FromSeconds(2));

        Assert.That(progress.Waiting, Is.EqualTo("Opening the board is taking longer than usual: 33 s so far, usually 20 s."));
    }

    [Test]
    public void EachStepsTime_IsItsOwn_AndNothingElses()
    {
        StartupProgress progress = Progress();
        _clock.Advance(TimeSpan.FromSeconds(1));
        progress.Doing("Reading your settings…");
        _clock.Advance(TimeSpan.FromSeconds(3));
        progress.Doing("Opening the board…");
        _clock.Advance(TimeSpan.FromSeconds(5));

        Assert.That(progress.End().Steps, Is.EqualTo(new Dictionary<string, TimeSpan>
        {
            ["Reading your settings…"] = TimeSpan.FromSeconds(3),
            ["Opening the board…"] = TimeSpan.FromSeconds(5),
        }));
    }

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
