using Theseus.Model.Resources;

namespace Theseus.Tests.Resources;

/// <summary>
/// When Theseus says the machine is under pressure and backs off. The figures are from the factory's full load recorded
/// on 2026-12-08 on a 20-processor, 64 GB machine: processors at 98%, memory down to nothing free, the disk 529% busy.
/// </summary>
[TestFixture]
public class PressureWatchTests
{
    private const long Gigabyte = 1024L * 1024 * 1024;

    private static readonly ProcessGroupLoad Builds = new("builds and tests", 50, 45, 11 * Gigabyte, 900);
    private static readonly ProcessGroupLoad Sessions = new("Claude sessions", 40, 20, 24 * Gigabyte, 100);

    private static LoadSample Sample(double cpu = 40, long available = 30 * Gigabyte, long committed = 84 * Gigabyte, double disk = 10,
        double queue = 0) =>
        new(cpu, new MemoryStatus(available, 64 * Gigabyte, committed, 150 * Gigabyte), new DiskLoad(disk, queue), [Builds, Sessions]);

    [Test]
    public void ThreeStrainedSamplesInARow_BeginPressure_AndOneDoesNot()
    {
        PressureWatch watch = new PressureWatch();

        PressureState first = watch.Observe(Sample(cpu: 98));
        watch.Observe(Sample(cpu: 98));
        PressureState third = watch.Observe(Sample(cpu: 98));

        Assert.Multiple(() =>
        {
            Assert.That(first.UnderPressure, Is.False);
            Assert.That(third.UnderPressure, Is.True);
            Assert.That(third.Started, Is.True);
            Assert.That(third.Heaviest, Is.EqualTo("processor 98% busy, most of it builds and tests (45%)"));
        });
    }

    [Test]
    public void ASpikeBetweenClearSamples_IsNotPressure()
    {
        PressureWatch watch = new PressureWatch();

        watch.Observe(Sample(cpu: 98));
        watch.Observe(Sample(cpu: 98));
        watch.Observe(Sample());
        PressureState after = watch.Observe(Sample(cpu: 98));

        Assert.That(after.UnderPressure, Is.False);
    }

    [Test]
    public void Pressure_EndsOnlyAfterSixClearSamples()
    {
        PressureWatch watch = new PressureWatch();

        for (int each = 0; each < PressureWatch.ToBegin; each++)
        {
            watch.Observe(Sample(available: 1 * Gigabyte));
        }

        List<PressureState> clear = [.. Enumerable.Range(0, PressureWatch.ToEnd).Select(_ => watch.Observe(Sample()))];

        Assert.Multiple(() =>
        {
            Assert.That(clear.Take(PressureWatch.ToEnd - 1).All(state => state.UnderPressure), Is.True);
            Assert.That(clear[^1].UnderPressure, Is.False);
            Assert.That(clear[^1].Ended, Is.True);
            Assert.That(clear[^1].Heaviest, Is.Empty);
        });
    }

    [Test]
    public void LowMemory_NamesWhatHoldsTheMost()
    {
        PressureWatch watch = new PressureWatch();
        PressureState state = null!;

        for (int each = 0; each < PressureWatch.ToBegin; each++)
        {
            state = watch.Observe(Sample(cpu: 98, available: Gigabyte / 2));
        }

        Assert.That(state.Heaviest, Is.EqualTo("0.5 GB of memory free, most held by Claude sessions (24.0 GB)"));
    }

    [Test]
    public void ABusyDiskWithAQueue_IsStrained_AndABusyDiskWithoutOneIsNot()
    {
        PressureWatch queued = new PressureWatch();
        PressureWatch flowing = new PressureWatch();
        PressureState withQueue = null!;
        PressureState withoutQueue = null!;

        for (int each = 0; each < PressureWatch.ToBegin; each++)
        {
            withQueue = queued.Observe(Sample(disk: 100, queue: 16));
            withoutQueue = flowing.Observe(Sample(disk: 100, queue: 1));
        }

        Assert.Multiple(() =>
        {
            Assert.That(withQueue.Heaviest, Is.EqualTo("disk 100% busy with 16 waiting, most of it builds and tests"));
            Assert.That(withoutQueue.UnderPressure, Is.False);
        });
    }

    [Test]
    public void NearlyAllMemoryPromised_IsStrained()
    {
        PressureWatch watch = new PressureWatch();
        PressureState state = null!;

        for (int each = 0; each < PressureWatch.ToBegin; each++)
        {
            state = watch.Observe(Sample(committed: 140 * Gigabyte));
        }

        Assert.That(state.Heaviest, Does.StartWith("93% of memory promised"));
    }
}
