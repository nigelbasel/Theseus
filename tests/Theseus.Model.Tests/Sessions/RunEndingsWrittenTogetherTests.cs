using Theseus.Model.Abstractions;
using Theseus.Model.Domain;
using Theseus.Model.Sessions;

namespace Theseus.Tests.Sessions;

/// <summary>Runs found ended together are written together: a log of thousands left open would otherwise hold the first refresh for minutes.</summary>
[TestFixture]
public class RunEndingsWrittenTogetherTests
{
    private static readonly DateTimeOffset WatchingSince = new(2026, 8, 27, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public void EveryRunLeftOpenBeforeWatchingBegan_IsEnded_InOneWrite()
    {
        WriteCountingLog log = new([.. Enumerable.Range(0, 500).Select(Open)]);

        IReadOnlyList<SessionRun> runs = new RunEndings(WatchingSince).Reconcile(log, [], WatchingSince.AddHours(1));

        Assert.Multiple(() =>
        {
            Assert.That(runs, Has.Count.EqualTo(500));
            Assert.That(runs.Select(run => run.ExitReason), Is.All.EqualTo(SessionExitReason.TheseusWasDown));
            Assert.That(log.Writes, Is.EqualTo(1));
        });
    }

    [Test]
    public void WithNoRunLeftOpen_NothingIsWritten()
    {
        WriteCountingLog log = new([Open(0) with { EndedUtc = WatchingSince, ExitReason = SessionExitReason.ClosedCleanly }]);

        new RunEndings(WatchingSince).Reconcile(log, [], WatchingSince.AddHours(1));

        Assert.That(log.Writes, Is.Zero);
    }

    private static SessionRun Open(int index) => new(Guid.NewGuid(), $"session-{index}", "contact-forms", "work", null, SessionLaunchMode.FirstRun,
        "Do the thing.", "Contact forms", "#208DD7", WatchingSince.AddHours(-1), null, null, null, null, SessionExitReason.Unknown);

    private sealed class WriteCountingLog(List<SessionRun> runs) : IRunLog
    {
        private readonly Dictionary<Guid, RunEnd> _ends = [];

        public int Writes { get; private set; }

        public void Append(SessionRun run) => runs.Add(run);

        public void AppendEnd(params IReadOnlyList<RunEnd> ends)
        {
            Writes++;

            foreach (RunEnd end in ends)
            {
                _ends.Add(end.RunId, end);
            }
        }

        public IReadOnlyList<SessionRun> Read() =>
            [.. runs.Select(run => _ends.TryGetValue(run.Id, out RunEnd? end) ? run with { EndedUtc = end.EndedUtc, ExitReason = end.Reason } : run)];
    }
}
