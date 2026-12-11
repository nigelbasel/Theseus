using Theseus.Model.Abstractions;
using Theseus.Model.Locks;

namespace Theseus.Tests.Locks;

[TestFixture]
public class ToldQueueTests
{
    private const string Session = "5b0c9d2e-session";

    private static readonly DateTimeOffset Nine = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

    private string _directory = string.Empty;
    private MovableClock _clock = null!;
    private FakeLiveness _liveness = null!;
    private LockBook _book = null!;
    private List<LockGrantNotice> _told = [];

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-told-{Guid.NewGuid():N}");
        _clock = new MovableClock(Nine);
        _liveness = new FakeLiveness();
        _liveness.Sessions.Add(Session);
        _told = [];
        _book = new LockBook(new LockStateStore(Path.Combine(_directory, "locks.json")),
            new LockHistory(Path.Combine(_directory, "locks-history.jsonl")), _liveness, _clock);
        _book.ToldGranted += (_, notice) => _told.Add(notice);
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
    public void AQueuedRequest_KeepsItsPlace_WithNobodyAskingAboutIt()
    {
        HoldWithProcess();
        LockAnswer queued = Queue();

        _clock.Advance(TimeSpan.FromMinutes(30));
        _book.Sweep();

        Assert.That(queued.Token, Is.Not.Null);
        Assert.That(_book.Snapshot().Any(ticket => ticket.Token == queued.Token), Is.True, "no process polls a queued request");
    }

    [Test]
    public void AQueuedRequest_LeavesTheQueue_WhenItsSessionEnds()
    {
        HoldWithProcess();
        LockAnswer queued = Queue();

        _liveness.Sessions.Clear();
        _book.Sweep();
        _book.Sweep();

        Assert.That(_book.Snapshot().Any(ticket => ticket.Token == queued.Token), Is.False);
    }

    [Test]
    public void AQueuedRequest_WithoutASessionToTell_IsRefused()
    {
        LockAnswer answer = _book.Request(new LockRequest(LockNames.Tests, "KITE-1190", "Api.Contacts.Tests", HoldMode.Process, @"C:\work\one", Told: true));

        Assert.That(answer.Status, Is.EqualTo(LockStatus.Refused));
        Assert.That(answer.Detail, Does.Contain("wait"));
    }

    [Test]
    public void AQueuedRequestsGrant_IsToldToItsSession_WithHowLongItHas()
    {
        string holder = HoldWithProcess();
        LockAnswer queued = Queue();

        _book.Release(holder);

        LockGrantNotice notice = _told.Single();
        Assert.That(notice.SessionId, Is.EqualTo(Session));
        Assert.That(notice.Card, Is.EqualTo("contacts-card"));
        Assert.That(notice.ReservedUntilUtc, Is.EqualTo(Nine + LockBook.ToldReservation));
        Assert.That(notice.Text, Does.Contain($"run --token {queued.Token}"));
        Assert.That(notice.Text, Does.Contain("10 minutes"));
    }

    [Test]
    public void AQueuedRequestGrantedAtOnce_IsAnsweredNotTold()
    {
        LockAnswer queued = Queue();

        Assert.That(queued.Status, Is.EqualTo(LockStatus.Granted));
        Assert.That(queued.ReservedUntilUtc, Is.EqualTo(Nine + LockBook.ToldReservation));
        Assert.That(_told, Is.Empty);
    }

    [Test]
    public void AToldGrant_PassesOn_WhenNotTakenUpInItsWindow()
    {
        string holder = HoldWithProcess();
        LockAnswer queued = Queue();
        _book.Release(holder);

        for (int minute = 0; minute <= LockBook.ToldReservation.TotalMinutes; minute++)
        {
            _clock.Advance(TimeSpan.FromMinutes(1));
            _book.Sweep();
        }

        Assert.That(_book.Check(queued.Token!).Status, Is.EqualTo(LockStatus.Ended));
    }

    [Test]
    public void AQueuedRequestAskedAgain_AndGrantedByThatAsking_IsStillToldItsToken()
    {
        HoldWithProcess();
        LockAnswer queued = Queue();
        _liveness.Processes.Clear();

        LockAnswer again = Queue();

        Assert.That(again.Status, Is.EqualTo(LockStatus.Granted));
        Assert.That(again.Token, Is.Null, "asking again proves nothing, so the answer carries no token");
        Assert.That(_told.Single().Token, Is.EqualTo(queued.Token), "the session that queued it is told instead");
    }

    [TestCase(Session, 1)]
    [TestCase("another-session", 0)]
    public void ARequestLeftByAKilledWait_IsToldOnceItsOwnSessionQueuesIt(string firstAsker, int told)
    {
        string holder = HoldWithProcess();
        Queue(owner: firstAsker, told: false);

        Queue();
        _book.Release(holder);

        Assert.That(_told, Has.Count.EqualTo(told));
    }

    [Test]
    public void AToldGrant_WhoseNoticeCouldNotBeLeft_PassesToTheNextInLine()
    {
        string holder = HoldWithProcess();
        LockAnswer queued = Queue();
        LockAnswer behind = _book.Request(new LockRequest(LockNames.Tests, "KITE-1201", "Api.Media.Tests", HoldMode.Process, @"C:\work\three"));
        _book.Release(holder);

        _book.Told(_told.Single(), new LockGrantTold(false, "The notice could not be left for the session that queued it."));

        Assert.That(_book.Check(queued.Token!).Status, Is.EqualTo(LockStatus.Ended));
        Assert.That(_book.Check(behind.Token!).Status, Is.EqualTo(LockStatus.Granted));
    }

    [Test]
    public void AToldGrant_WhoseNoticeWasLeft_KeepsItsGrant()
    {
        string holder = HoldWithProcess();
        LockAnswer queued = Queue();
        _book.Release(holder);

        _book.Told(_told.Single(), new LockGrantTold(true, "Told with the session's next turn."));

        Assert.That(_book.Check(queued.Token!).Status, Is.EqualTo(LockStatus.Granted));
    }

    private LockAnswer Queue(string owner = Session, bool told = true) =>
        _book.Request(new LockRequest(LockNames.Tests, "KITE-1190", "Api.Contacts.Tests", HoldMode.Process, @"C:\work\two",
            Owner: owner, Card: "contacts-card", Command: "dotnet test Api.Contacts.Tests", Told: told));

    private string HoldWithProcess()
    {
        LockAnswer answer = _book.Request(new LockRequest(LockNames.Tests, "Legacy job migration", "PersistenceTests.Jobs", HoldMode.Process, @"C:\work\one"));
        _liveness.Processes[20036] = "start-20036";
        _book.Attach(answer.Token!, 20036);

        return answer.Token!;
    }

    private sealed class MovableClock(DateTimeOffset start) : IClock
    {
        public DateTimeOffset UtcNow { get; private set; } = start;

        public void Advance(TimeSpan span) => UtcNow += span;
    }

    private sealed class FakeLiveness : ILockLiveness
    {
        public Dictionary<int, string> Processes { get; } = [];

        public HashSet<string> Sessions { get; } = [];

        public string? StartOf(int processId) => Processes.GetValueOrDefault(processId);

        public bool IsSessionAlive(string sessionId) => Sessions.Contains(sessionId);
    }
}
