namespace Theseus.Tests.Performance;

[TestFixture]
public class SoakBoardTests
{
    [Test]
    public void AnOperationHoldingTheWindow150Ms_IsRecordedAsAbout150Ms_AndNamedForWhatRan()
    {
        SoakLatencies latencies = new();
        using SoakBoard board = new(() => Task.CompletedTask, TimeSpan.FromHours(1), latencies);

        board.Dispatcher.Invoke(HoldFor150Ms);

        Assert.That(() => latencies.Of("window hold").Count, Is.EqualTo(1).After(2000, 20));
        Assert.Multiple(() =>
        {
            Assert.That(latencies.Of("window hold")[0], Is.InRange(140, 400));
            Assert.That(latencies.All().Select(each => each.Name), Has.One.EqualTo($"held by {nameof(SoakBoardTests)}.{nameof(HoldFor150Ms)}"));
        });
    }

    [Test]
    public void AnOperationWithinTheBudget_IsNotRecorded()
    {
        SoakLatencies latencies = new();
        using SoakBoard board = new(() => Task.CompletedTask, TimeSpan.FromHours(1), latencies);

        board.Dispatcher.Invoke(() => Thread.Sleep(50));
        board.Dispatcher.Invoke(() => { });

        Assert.That(latencies.Of("window hold"), Is.Empty);
    }

    [Test]
    public void AHoldThatEndsABoardStepsReading_IsNamedForTheStepItApplies()
    {
        SoakLatencies latencies = new();
        using SoakBoard board = new(() => Task.CompletedTask, TimeSpan.FromHours(1), latencies);

        board.Dispatcher.Invoke(() =>
        {
            board.Reading("board").Dispose();
            Thread.Sleep(150);
        });

        Assert.That(() => latencies.All().Select(each => each.Name), Has.One.EqualTo("held by apply board").After(2000, 20));
    }

    private static void HoldFor150Ms() => Thread.Sleep(150);
}
