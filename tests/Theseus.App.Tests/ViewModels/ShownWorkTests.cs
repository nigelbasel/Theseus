using Theseus.App.ViewModels;

namespace Theseus.Tests.ViewModels;

/// <summary>Background work is on the busy line by its name from its start until its result is in.</summary>
[TestFixture]
public class ShownWorkTests
{
    private readonly BusyLineViewModel _line = new();

    [Test]
    public async Task Work_IsNamedUntilItIsDone_AndRunsOffTheCallersThread()
    {
        using ManualResetEventSlim held = new();
        int caller = Environment.CurrentManagedThreadId;
        Task<int> work = _line.Work.Run("Counting…", () =>
        {
            held.Wait(TimeSpan.FromSeconds(10));

            return Environment.CurrentManagedThreadId;
        });
        string named = _line.Text;
        held.Set();
        int ran = await work;

        Assert.That((named, _line.IsBusy, ran == caller), Is.EqualTo(("Counting…", false, false)));
    }

    [Test]
    public async Task WorkThatIsAsynchronous_IsNamedUntilItsLastStepIsDone()
    {
        TaskCompletionSource<int> last = new();
        Task<int> work = _line.Work.Run("Asking…", async () => await last.Task);
        string named = _line.Text;
        last.SetResult(3);

        Assert.That((named, await work, _line.IsBusy), Is.EqualTo(("Asking…", 3, false)));
    }

    [Test]
    public void WorkThatFails_LeavesTheLine_AndGivesItsFailure()
    {
        Assert.That(async () => await _line.Work.Run("Failing…", () => throw new IOException("the disk is gone")), Throws.InstanceOf<IOException>());
        Assert.That(_line.IsBusy, Is.False);
    }

    [TestCase("")]
    [TestCase(" ")]
    public void WorkWithNoName_IsRefused(string name)
    {
        Assert.That(async () => await _line.Work.Run(name, () => 1), Throws.InstanceOf<ArgumentException>());
        Assert.That(() => _line.Work.Every(name, TimeSpan.Zero, TimeSpan.FromHours(1), () => { }), Throws.InstanceOf<ArgumentException>());
    }

    [Test]
    public async Task WorkDoneOnATimer_IsNamedEachTime()
    {
        string? named = null;
        using ManualResetEventSlim ran = new();

        await using (_line.Work.Every("Looking…", TimeSpan.Zero, TimeSpan.FromHours(1), () =>
        {
            named = _line.Text;
            ran.Set();
        }))
        {
            Assert.That(ran.Wait(TimeSpan.FromSeconds(10)), Is.True);
        }

        Assert.That(named, Is.EqualTo("Looking…"));
    }

    [Test]
    public void JobsBegunAndEndedOnManyThreads_LeaveTheLineEmpty()
    {
        Parallel.For(0, 1000, index => _line.Begin($"Job {index}").Dispose());

        Assert.That((_line.IsBusy, _line.Text), Is.EqualTo((false, string.Empty)));
    }
}
