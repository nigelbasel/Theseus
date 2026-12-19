using Theseus.App.ViewModels;
using Theseus.Model.Abstractions;
using Theseus.Model.Locks;
using Theseus.Tests.Windows;

namespace Theseus.Tests.Locks;

/// <summary>A button on the locks panel shows its work is under way until it is done, and a second press meanwhile does nothing.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public class LockUnderWayTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    private string _directory = string.Empty;
    private LockBook _book = null!;
    private LocksViewModel _locks = null!;
    private ManualResetEventSlim _done = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-lock-under-way-{Guid.NewGuid():N}");
        _book = new LockBook(new LockStateStore(Path.Combine(_directory, "locks.json")),
            new LockHistory(Path.Combine(_directory, "locks-history.jsonl")), new AlwaysAlive(), new FixedClock());

        foreach (string who in new[] { "holder", "first", "second", "third" })
        {
            _book.Request(new LockRequest(LockNames.Llama, who, "work", HoldMode.Session, $@"C:\work\{who}") { SessionId = who });
        }

        _locks = new LocksViewModel(_book, () => Nine);
        _done = new ManualResetEventSlim();
        int window = Environment.CurrentManagedThreadId;
        _book.Changed += (_, _) =>
        {
            if (Environment.CurrentManagedThreadId != window)
            {
                _done.Wait(TimeSpan.FromSeconds(10));
            }
        };
    }

    [TearDown]
    public void TearDown()
    {
        _done.Set();
        _locks.Dispose();
        _done.Dispose();

        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Test]
    public void AWaiterBeingMoved_SaysSo_AndOffersNothingMore_UntilItIsDone()
    {
        LockWaiterViewModel waiter = Waiting("first");

        waiter.MoveDownCommand.Execute(null);

        Assert.That((waiter.IsUnderWay, waiter.MoveDownCommand.CanExecute(null), waiter.CancelCommand.CanExecute(null)), Is.EqualTo((true, false, false)));

        _done.Set();
        PumpUntil(() => !waiter.IsUnderWay);

        Assert.That((waiter.IsUnderWay, waiter.CancelCommand.CanExecute(null)), Is.EqualTo((false, true)));
    }

    [Test]
    public void MoveDownPressedTwice_MovesOnePlace()
    {
        LockWaiterViewModel waiter = Waiting("first");

        waiter.MoveDownCommand.Execute(null);
        waiter.MoveDownCommand.Execute(null);
        _done.Set();
        PumpUntil(() => !waiter.IsUnderWay);

        Assert.That(_book.Snapshot().Where(ticket => !ticket.IsHolder).Select(ticket => ticket.Who), Is.EqualTo(new[] { "second", "first", "third" }));
    }

    private LockWaiterViewModel Waiting(string who) => _locks.Rows.SelectMany(row => row.Waiting).First(waiter => waiter.Who == who);

    private static void PumpUntil(Func<bool> done)
    {
        DateTime giveUp = DateTime.UtcNow.AddSeconds(10);

        while (!done() && DateTime.UtcNow < giveUp)
        {
            DialogHost.Pump();
            Thread.Sleep(10);
        }
    }

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow => Nine;
    }

    private sealed class AlwaysAlive : ILockLiveness
    {
        public string? StartOf(int processId) => "start";

        public bool IsSessionAlive(string sessionId) => true;
    }
}
