using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Abstractions;
using Theseus.Model.Locks;
using Theseus.Model.Sessions;
using Theseus.Model.Stopping;
using Theseus.Model.Terminal;
using Theseus.Tests.Windows;

namespace Theseus.Tests.Locks;

[TestFixture]
[Apartment(ApartmentState.STA)]
public class LockMemoryAndTellTests
{
    private const string Session = "5b0c9d2e-7f41-4c1a-9b8e-2d6f0a3c1e55";

    private static readonly DateTimeOffset Nine = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

    private string _directory = string.Empty;
    private List<(int Pid, string Line)> _typed = [];

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-lock-tell-{Guid.NewGuid():N}");
        _typed = [];
    }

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

        while ((locks.MemoryHold.Length == 0 || locks.MemoryFree.Length == 0) && DateTime.UtcNow < giveUp)
        {
            DialogHost.Pump();
            Thread.Sleep(10);
        }

        Assert.That(locks.MemoryHold, Does.Contain("10.0 GB free"));
        Assert.That(locks.MemoryHold, Does.Contain("vmmemWSL 20.0 GB"));
        Assert.That(locks.Summary, Does.Contain("held back for memory"));
        Assert.That(locks.MemoryFree, Is.EqualTo("10.0 GB free of 64.0 GB"));
    }

    [Test]
    public void AGrant_IsLeftForTheQueuingSessionsNextTurn()
    {
        StopRequestStore store = new StopRequestStore(Path.Combine(_directory, "tells"));
        LockGrantTells tells = Tells(store, hookInstalled: true);

        LockGrantTold told = tells.Tell(Notice(Session));

        Assert.That(told.Left, Is.True);
        Assert.That(_typed, Is.Empty, "no session is open to wake");

        PendingStopRequest? waiting = store.Waiting(Session);
        Assert.That(waiting, Is.Not.Null);
        Assert.That(waiting!.Text, Does.Contain("run --token token-1"));
        Assert.That(waiting.ExpiresUtc, Is.EqualTo(Nine + LockBook.ToldReservation), "a tell after the grant has lapsed would mislead");
    }

    [Test]
    public void AnIdleSession_IsWokenToTakeItsGrant()
    {
        LockGrantTells tells = Tells(new StopRequestStore(Path.Combine(_directory, "tells")), hookInstalled: true, Live("idle"));

        LockGrantTold told = tells.Tell(Notice(Session));

        Assert.That(told.Left, Is.True);
        Assert.That(_typed, Is.EqualTo(new[] { (4242, StopRouting.HandInMarker) }));
        Assert.That(told.Detail, Does.Contain("woken"));
    }

    [Test]
    public void ABusySession_IsNotWoken_ItTakesTheGrantWithItsNextTurn()
    {
        LockGrantTells tells = Tells(new StopRequestStore(Path.Combine(_directory, "tells")), hookInstalled: true, Live("busy"));

        LockGrantTold told = tells.Tell(Notice(Session));

        Assert.That(told.Left, Is.True);
        Assert.That(_typed, Is.Empty);
    }

    [Test]
    public void AGrantThatCannotBeLeft_WakesNobody()
    {
        LockGrantTells tells = Tells(new StopRequestStore(Path.Combine(_directory, "tells")), hookInstalled: true, Live("idle"));

        LockGrantTold told = tells.Tell(Notice("not-a-session-id"));

        Assert.That(told.Left, Is.False);
        Assert.That(_typed, Is.Empty);
    }

    [Test]
    public void WithoutTheStopHook_NothingIsLeft_SinceNoSessionWouldTakeIt()
    {
        StopRequestStore store = new StopRequestStore(Path.Combine(_directory, "tells"));
        LockGrantTells tells = Tells(store, hookInstalled: false, Live("idle"));

        LockGrantTold told = tells.Tell(Notice(Session));

        Assert.That(told.Left, Is.False);
        Assert.That(told.Detail, Does.Contain("hook"));
        Assert.That(store.Waiting(Session), Is.Null);
        Assert.That(_typed, Is.Empty);
    }

    [Test]
    public void AnIdleSessionThatCannotBeWoken_IsStillLeftItsGrant_AndSaysThePressNeeded()
    {
        LockGrantTells tells = new LockGrantTells(new NextTurnTells(new StopRequestStore(Path.Combine(_directory, "tells"))),
            new Sessions([Live("idle")]), key => $"Card {key}", () => true, (_, _) => ConsoleTypingOutcome.NotAttached);

        LockGrantTold told = tells.Tell(Notice(Session));

        Assert.That(told.Left, Is.True);
        Assert.That(told.Detail, Does.Contain("press Enter"));
    }

    private LockGrantTells Tells(StopRequestStore store, bool hookInstalled, params LiveSession[] live) =>
        new(new NextTurnTells(store), new Sessions(live), key => $"Card {key}", () => hookInstalled, (pid, line) =>
        {
            _typed.Add((pid, line));

            return ConsoleTypingOutcome.Sent;
        });

    private static LockGrantNotice Notice(string sessionId) =>
        new("token-1", "contacts-card", sessionId, "tests", "Contacts suite", "the suite's command", Nine, Nine + LockBook.ToldReservation);

    private static LiveSession Live(string status) => new(4242, Session, @"C:\work\two", "contacts", status, "cli", Nine);

    private sealed class Sessions(LiveSession[] live) : IClaudeSessionRegistry
    {
        public SessionRegistrySnapshot Read() => new(live, 0, 0);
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
}
