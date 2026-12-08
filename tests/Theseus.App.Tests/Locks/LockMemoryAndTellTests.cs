using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Abstractions;
using Theseus.Model.Locks;
using Theseus.Model.Sessions;
using Theseus.Model.Stopping;
using Theseus.Tests.Windows;


namespace Theseus.Tests.Locks;

[TestFixture]
[Apartment(ApartmentState.STA)]
public class LockMemoryAndTellTests
{
    private const string Session = "5b0c9d2e-7f41-4c1a-9b8e-2d6f0a3c1e55";

    private static readonly DateTimeOffset Nine = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);


    private string _directory = string.Empty;

    [SetUp]
    public void SetUp() => _directory = Path.Combine(Path.GetTempPath(), $"theseus-lock-tell-{Guid.NewGuid():N}");

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Test]
    public void TheLockStrip_SaysWhatIsHeldBackForMemory_AndWhatHoldsTheMost()
    {
        LockBook book = new LockBook(
            new LockStateStore(Path.Combine(_directory, "locks.json")),
            new LockHistory(Path.Combine(_directory, "locks-history.jsonl")),
            new AlwaysAlive(),
            new FixedClock(),
            memory: new ShortMemory());
        book.Request(new LockRequest(LockNames.Tests, "KITE-1190", "Api.Contacts.Tests", HoldMode.Process, @"C:\work\one"));

        using LocksViewModel locks = new LocksViewModel(book, () => Nine);
        DateTime giveUp = DateTime.UtcNow.AddSeconds(10);

        while (locks.MemoryHold.Length == 0 && DateTime.UtcNow < giveUp)
        {
            DialogHost.Pump();
            Thread.Sleep(10);
        }

        Assert.That(locks.MemoryHold, Does.Contain("10.0 GB free"));
        Assert.That(locks.MemoryHold, Does.Contain("vmmemWSL 20.0 GB"));
        Assert.That(locks.Summary, Does.Contain("held back for memory"));
    }

    [Test]
    public void AGrant_IsLeftForTheQueuingSessionsNextTurn()
    {
        StopRequestStore store = new StopRequestStore(Path.Combine(_directory, "tells"));
        LockGrantTells tells = new LockGrantTells(new NextTurnTells(store), new NoSessions(), key => $"Card {key}");
        LockGrantNotice notice = new LockGrantNotice("token-1", "contacts-card", Session, "tests", "Contacts suite",
            "the suite's command", Nine, Nine + LockBook.ToldReservation);

        Assert.That(tells.Tell(notice), Is.True);

        PendingStopRequest? waiting = store.Waiting(Session);
        Assert.That(waiting, Is.Not.Null);
        Assert.That(waiting!.Text, Does.Contain("run --token token-1"));
        Assert.That(waiting.ExpiresUtc, Is.EqualTo(Nine + LockBook.ToldReservation), "a tell after the grant has lapsed would mislead");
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

    private sealed class ShortMemory : IMachineMemory
    {
        public MemoryReading? Read() => new(10 * MemorySize.Gigabyte, 64 * MemorySize.Gigabyte);

        public IReadOnlyList<MemoryConsumer> Biggest(int count) => [new MemoryConsumer("vmmemWSL", 20 * MemorySize.Gigabyte)];
    }

    private sealed class NoSessions : IClaudeSessionRegistry
    {
        public SessionRegistrySnapshot Read() => SessionRegistrySnapshot.Empty;
    }
}
