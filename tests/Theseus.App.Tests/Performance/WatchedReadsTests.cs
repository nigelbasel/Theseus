using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Performance;

/// <summary>The slowed stores catch a read on the window's thread, so a press that passes them made none.</summary>
[TestFixture]
public class WatchedReadsTests
{
    private ShellFixture _fixture = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero));
        _fixture.Card("one");
        _fixture.Reads.Takes = TimeSpan.FromMilliseconds(1);
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void ARefreshOnTheWindowsThread_IsCaught_ReadingPlansAndStopRequests()
    {
        _fixture.Shell.Reconcile.Run();

        IEnumerable<string> read = _fixture.Reads.OnTheWindow.Select(said => said.Split(", asked for by ")[0]);
        Assert.That(read, Is.SupersetOf(new[] { "ISessionPlanFiles.Keys", "ISessionPlanFiles.TryRead", "IStopRequestStore.Pending" }));
    }

    [Test]
    public void AReadOffTheWindowsThread_IsNotNoted()
    {
        Task.Run(() => _fixture.Shell.Board.ReadPlans()).GetAwaiter().GetResult();

        Assert.That(_fixture.Reads.OnTheWindow, Is.Empty);
    }
}
