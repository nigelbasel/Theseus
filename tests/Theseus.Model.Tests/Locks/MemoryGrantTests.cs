using Theseus.Model.Abstractions;
using Theseus.Model.Locks;

namespace Theseus.Tests.Locks;

[TestFixture]
public class MemoryGrantTests
{
    private const long Gb = 1L << 30;

    private static readonly DateTimeOffset Nine = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

    private string _directory = string.Empty;
    private MovableClock _clock = null!;
    private FakeLiveness _liveness = null!;
    private FakeMemory _memory = null!;
    private MemoryRule _rule = MemoryRule.Default;
    private LockBook _book = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-memory-{Guid.NewGuid():N}");
        _clock = new MovableClock(Nine);
        _liveness = new FakeLiveness();
        _memory = new FakeMemory { Free = 40 * Gb };
        _rule = MemoryRule.Default;
        _book = Open();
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
    public void ASuite_IsHeldBack_WhileFreeMemoryIsBelowTheFloorPlusItsSize()
    {
        _memory.Free = 14 * Gb;

        LockAnswer answer = Ask("KITE-1190", "Api.Contacts.Tests");

        Assert.That(answer.Status, Is.EqualTo(LockStatus.Waiting));
        Assert.That(answer.Detail, Does.Contain("memory"));
        Assert.That(answer.Detail, Does.Contain("14.0 GB free"));
    }

    [Test]
    public void ASuiteHeldBackForMemory_IsGranted_OnceMemoryIsFree()
    {
        _memory.Free = 14 * Gb;
        LockAnswer waiting = Ask("KITE-1190", "Api.Contacts.Tests");

        _memory.Free = 20 * Gb;

        Assert.That(_book.Check(waiting.Token!).Status, Is.EqualTo(LockStatus.Granted));
    }

    [Test]
    public void ASuitesSize_IsOverriddenByItsLabel()
    {
        _rule = MemoryRule.Default with { SuitesGb = new Dictionary<string, double> { ["Api.Contacts.Tests"] = 1 } };
        _book = Open();
        _memory.Free = 14 * Gb;

        Assert.That(Ask("KITE-1190", "Api.Contacts.Tests").Status, Is.EqualTo(LockStatus.Granted));
    }

    [Test]
    public void ALabelsSize_AppliesToEachStepOfItsSequence()
    {
        _rule = MemoryRule.Default with { SuitesGb = new Dictionary<string, double> { ["Api.Contacts.Tests"] = 1 } };

        Assert.That(_rule.SizeOf("Api.Contacts.Tests (step 2 of 3)"), Is.EqualTo(1 * Gb));
        Assert.That(_rule.SizeOf("Something else"), Is.EqualTo(4 * Gb));
    }

    [Test]
    public void AGrantedRunsExpectedMemory_IsCountedUntilItIsInUse()
    {
        _memory.Free = 19 * Gb;
        string first = HoldWithProcess("KITE-1190", "Api.Contacts.Tests", 20036, @"C:\work\one");

        LockAnswer second = Ask("LEDGER", "Api.Ledger.Tests", @"C:\work\two", scope: "sql-containers=1");

        Assert.That(_book.Check(first).Status, Is.EqualTo(LockStatus.Granted));
        Assert.That(second.Status, Is.EqualTo(LockStatus.Waiting), "19 free less the first run's 4 still to come leaves 15, below 12 + 4");
    }

    [Test]
    public void MemoryOneRunHasTaken_IsNotCountedAsTakenByTheRunsGrantedBesideIt()
    {
        _memory.Free = 24 * Gb;

        foreach (string who in new[] { "Board card", "Links card", "Locks card" })
        {
            Assert.That(AskForTheseusSuite(who).Status, Is.EqualTo(LockStatus.Granted));
        }

        _memory.Free = 20 * Gb;

        Assert.That(AskForTheseusSuite("Window card").Status, Is.EqualTo(LockStatus.Waiting),
            "20 free less the 8 two runs have still to take leaves 12, below 12 + 4");
    }

    [Test]
    public void ATheseusSuite_RunsBesideTheTestsLock_AndBesideAnother()
    {
        Ask("KITE-1190", "Api.Contacts.Tests");

        Assert.That(AskForTheseusSuite("Board card").Status, Is.EqualTo(LockStatus.Granted));
        Assert.That(AskForTheseusSuite("Links card").Status, Is.EqualTo(LockStatus.Granted));
    }

    [Test]
    public void ATheseusSuite_IsHeldBack_WhileRunningSuitesAreExpectedToTakeTheMemory()
    {
        _memory.Free = 19 * Gb;
        HoldWithProcess("KITE-1190", "Api.Contacts.Tests", 20036, @"C:\work\one");

        LockAnswer suite = AskForTheseusSuite("Board card");

        Assert.That(suite.Status, Is.EqualTo(LockStatus.Waiting));
        Assert.That(suite.Detail, Does.Contain("held back for memory"));
    }

    [Test]
    public void ATheseusSuite_IsNotHeldAlone_UnderATableSavedBeforeItsResourceWasKnown()
    {
        ResourceTable saved = new(ResourceTable.SeedRules);
        _book = Open(saved);
        Ask("KITE-1190", "Api.Contacts.Tests");

        Assert.That(AskForTheseusSuite("Board card").Status, Is.EqualTo(LockStatus.Granted));
        Assert.That(_book.NeedsRuling(), Is.Empty);
    }

    [Test]
    public void ASessionHold_IsNotHeldBackForMemory()
    {
        _memory.Free = 2 * Gb;

        LockAnswer answer = _book.Request(new LockRequest(LockNames.DevStack, "KITE-679", "WREN editor", HoldMode.Session, SessionId: "s-1"));

        Assert.That(answer.Status, Is.EqualTo(LockStatus.Granted));
    }

    [Test]
    public void ALaterSmallerSuite_DoesNotGoAheadOfOneHeldBackForMemory()
    {
        _rule = MemoryRule.Default with { SuitesGb = new Dictionary<string, double> { ["Big.Tests"] = 8, ["Small.Tests"] = 1 } };
        _book = Open();
        _memory.Free = 17 * Gb;

        LockAnswer big = Ask("KITE-1190", "Big.Tests", @"C:\work\one", scope: "sql-containers=1");
        LockAnswer small = Ask("LEDGER", "Small.Tests", @"C:\work\two", scope: "docker-build=1");

        Assert.That(big.Status, Is.EqualTo(LockStatus.Waiting));
        Assert.That(small.Status, Is.EqualTo(LockStatus.Waiting), "memory is granted in queue order");
    }

    [Test]
    public void WithoutAMemoryReading_NothingIsHeldBack()
    {
        _memory.Unreadable = true;

        Assert.That(Ask("KITE-1190", "Api.Contacts.Tests").Status, Is.EqualTo(LockStatus.Granted));
    }

    [Test]
    public void TheHoldBack_IsShownWithTheFreeFigureAndTheBiggestConsumers()
    {
        _memory.Free = 14 * Gb;
        _memory.Consumers = [new MemoryConsumer("vmmemWSL", 21 * Gb), new MemoryConsumer("claude ×23", 14 * Gb)];

        Ask("KITE-1190", "Api.Contacts.Tests");
        MemoryHold? hold = _book.MemoryHeldBack();

        Assert.That(hold, Is.Not.Null);
        Assert.That(hold!.Text, Does.Contain("KITE-1190"));
        Assert.That(hold.Text, Does.Contain("14.0 GB free"));
        Assert.That(hold.Text, Does.Contain("16.0 GB"));
        Assert.That(hold.Text, Does.Contain("vmmemWSL 21.0 GB"));
    }

    [Test]
    public void NothingHeldBack_ShowsNoHold()
    {
        Ask("KITE-1190", "Api.Contacts.Tests");

        Assert.That(_book.MemoryHeldBack(), Is.Null);
    }

    [Test]
    public void ARunsPeak_IsRecordedFromTheLowestFreeMemoryWhileItHeld()
    {
        _memory.Free = 30 * Gb;
        string token = HoldWithProcess("KITE-1190", "Api.Contacts.Tests", 20036, @"C:\work\one");

        _memory.Free = 24 * Gb;
        _book.Sweep();
        _memory.Free = 26 * Gb;
        _book.Sweep();
        _book.Finish(token, 0);

        Assert.That(_book.RecentRuns().Last().PeakBytes, Is.EqualTo(6 * Gb));
        LockEvent released = new LockHistory(Path.Combine(_directory, "locks-history.jsonl")).Read().Last();
        Assert.That(released.PeakBytes, Is.EqualTo(6 * Gb));
    }

    private LockAnswer Ask(string who, string purpose, string folder = @"C:\work\one", string? scope = null) =>
        _book.Request(new LockRequest(scope is null ? LockNames.Tests : string.Empty, who, purpose, HoldMode.Process, folder,
            Scope: scope is null ? null : ScopeText.Parse(System.Text.Json.Nodes.JsonValue.Create(scope))));

    private LockAnswer AskForTheseusSuite(string who) =>
        _book.Request(new LockRequest(string.Empty, who, "App tests", HoldMode.Process, @"C:\work\theseus",
            Command: "dotnet test tests/Theseus.App.Tests --no-build"));

    private string HoldWithProcess(string who, string purpose, int processId, string folder)
    {
        LockAnswer answer = Ask(who, purpose, folder, scope: "sql-containers=1");
        _liveness.Processes[processId] = $"start-{processId}";
        _book.Attach(answer.Token!, processId);

        return answer.Token!;
    }

    private LockBook Open(ResourceTable? table = null) =>
        new(new LockStateStore(Path.Combine(_directory, "locks.json")),
            new LockHistory(Path.Combine(_directory, "locks-history.jsonl")),
            _liveness,
            _clock,
            table: table,
            memory: _memory,
            memoryRule: () => _rule);

    private sealed class MovableClock(DateTimeOffset start) : IClock
    {
        public DateTimeOffset UtcNow { get; private set; } = start;
    }

    private sealed class FakeLiveness : ILockLiveness
    {
        public Dictionary<int, string> Processes { get; } = [];

        public string? StartOf(int processId) => Processes.GetValueOrDefault(processId);

        public bool IsSessionAlive(string sessionId) => true;
    }

    private sealed class FakeMemory : IMachineMemory
    {
        public long Free { get; set; }

        public bool Unreadable { get; set; }

        public IReadOnlyList<MemoryConsumer> Consumers { get; set; } = [];

        public MemoryReading? Read() => Unreadable ? null : new MemoryReading(Free, 64 * Gb);

        public IReadOnlyList<MemoryConsumer> Biggest(int count) => [.. Consumers.Take(count)];
    }
}
