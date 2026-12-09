using Theseus.Model.Mcp;

namespace Theseus.Tests.Mcp;

[TestFixture]
public class CallTimesTests
{
    [Test]
    public void TheSummary_CountsEachCallAndNamesTheSlowest_InNameOrder()
    {
        CallTimes times = new();
        times.Record("tool whoami", TimeSpan.FromMilliseconds(12));
        times.Record("lock check", TimeSpan.FromMilliseconds(3));
        times.Record("tool whoami", TimeSpan.FromMilliseconds(82));

        Assert.That(times.Summary(), Is.EqualTo("calls: lock check 1, slowest 3 ms; tool whoami 2, slowest 82 ms"));
    }

    [Test]
    public void TheSummary_StartsCountingAgain_AndIsNullWithNoCalls()
    {
        CallTimes times = new();
        times.Record("tool whoami", TimeSpan.FromMilliseconds(12));
        times.Summary();

        Assert.That(times.Summary(), Is.Null);
    }
}
