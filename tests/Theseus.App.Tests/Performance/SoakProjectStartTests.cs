namespace Theseus.Tests.Performance;

[TestFixture]
[NonParallelizable]
public class SoakProjectStartTests
{
    [Test]
    public async Task StartingTheProject_OpensATerminalForEachOfItsTenCards_AndIsMeasured()
    {
        SoakLatencies latencies = new();
        using SoakBoard window = new(() => Task.CompletedTask, TimeSpan.FromHours(1), latencies);
        using SoakProjectStart start = new(window.Dispatcher, latencies);

        bool opened = await start.PressAsync(TimeSpan.FromSeconds(60));

        Assert.Multiple(() =>
        {
            Assert.That(opened, Is.True, "every card's terminal opened");
            Assert.That(latencies.Of("project start").Count, Is.EqualTo(1));
        });
    }
}
