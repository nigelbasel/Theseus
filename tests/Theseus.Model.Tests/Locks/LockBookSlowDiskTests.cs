using System.Diagnostics;
using Theseus.Model.Abstractions;
using Theseus.Model.Locks;

namespace Theseus.Tests.Locks;

[TestFixture]
public class LockBookSlowDiskTests
{
    private static readonly TimeSpan Answered = TimeSpan.FromMilliseconds(500);

    private string _directory = string.Empty;
    private LockBook _book = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-locks-slow-{Guid.NewGuid():N}");
        _book = new LockBook(new LockStateStore(State), new LockHistory(Path.Combine(_directory, "locks-history.jsonl")),
            new AllAlive(), new SystemClock());
        Ask("first", "Api.Contacts.Tests");
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private string State => Path.Combine(_directory, "locks.json");

    [Test]
    public async Task WhileAChangeIsStillBeingWritten_ReadsAndChecksAreAnsweredAtOnce()
    {
        LockAnswer held;
        Task<LockAnswer> asking;

        using (new FileStream(State, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            asking = Task.Run(() => Ask("second", "Api.Ledger.Tests"));
            await Task.Delay(200);

            Stopwatch reading = Stopwatch.StartNew();
            IReadOnlyList<LockTicket> tickets = _book.Snapshot();
            held = _book.Check(tickets[0].Token);
            reading.Stop();

            Assert.Multiple(() =>
            {
                Assert.That(asking.IsCompleted, Is.False, "the second request is still waiting for the disk");
                Assert.That(reading.Elapsed, Is.LessThan(Answered), "reading the book does not wait for the disk");
                Assert.That(tickets.Select(ticket => ticket.Who), Is.EqualTo(new[] { "first", "second" }));
            });
        }

        Assert.That((await asking).Status, Is.EqualTo(LockStatus.Waiting));
        Assert.That(held.Status, Is.EqualTo(LockStatus.Granted));
    }

    [Test]
    public void ABurstOfChanges_LeavesTheNewestStateOnDisk()
    {
        Parallel.For(0, 12, index => Ask($"asker {index}", $"Suite.{index}.Tests"));

        LockBook reopened = new(new LockStateStore(State), new LockHistory(Path.Combine(_directory, "locks-history.jsonl")),
            new AllAlive(), new SystemClock());

        Assert.That(reopened.Snapshot().Select(ticket => ticket.Who), Is.EquivalentTo(_book.Snapshot().Select(ticket => ticket.Who)));
        Assert.That(new LockHistory(Path.Combine(_directory, "locks-history.jsonl")).Read().Count(entry => entry.Kind == LockEventKind.Requested),
            Is.EqualTo(13), "every request is in the history");
    }

    private LockAnswer Ask(string who, string purpose) =>
        _book.Request(new LockRequest(LockNames.Tests, who, purpose, HoldMode.Process, @"C:\dev\work"));

    private sealed class AllAlive : ILockLiveness
    {
        public string? StartOf(int processId) => "start";

        public bool IsSessionAlive(string sessionId) => true;
    }
}
