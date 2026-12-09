namespace Theseus.Tests.Performance;

[TestFixture]
public class SoakLatenciesTests
{
    [Test]
    public void ACallThatBeganInTheWarmUp_AndEndsAfterIt_IsSetApartWithTheWarmUp()
    {
        SoakLatencies latencies = new();
        latencies.CountFromNow();

        latencies.Add("tool whoami", 20_000);

        Assert.Multiple(() =>
        {
            Assert.That(latencies.Of("tool whoami"), Is.Empty);
            Assert.That(latencies.Outliers(), Is.Empty);
            Assert.That(latencies.WarmUp(), Is.EqualTo(new[] { ("tool whoami", 20_000d) }));
        });
    }

    [Test]
    public void ACallThatBeganAfterTheWarmUp_IsCounted()
    {
        SoakLatencies latencies = new();
        latencies.CountFromNow();
        Thread.Sleep(50);

        latencies.Add("tool whoami", 5);

        Assert.Multiple(() =>
        {
            Assert.That(latencies.Of("tool whoami"), Is.EqualTo(new[] { 5d }));
            Assert.That(latencies.WarmUp(), Is.Empty);
        });
    }

    [Test]
    public void WhatWasMeasuredBeforeTheWarmUpEnded_IsSetApart_KeepingTheSlowestOfEach()
    {
        SoakLatencies latencies = new();
        latencies.Add("lock check", 300);
        latencies.Add("lock check", 4_000);

        latencies.CountFromNow();

        Assert.Multiple(() =>
        {
            Assert.That(latencies.All(), Is.Empty);
            Assert.That(latencies.WarmUp(), Is.EqualTo(new[] { ("lock check", 4_000d) }));
        });
    }
}
