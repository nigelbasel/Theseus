using Theseus.Model.Domain;
using Theseus.Model.Persistence;
using Theseus.Model.Sessions;

namespace Theseus.Tests.Sessions;

/// <summary>Another program can hold the run log for a moment; the endings it kept from being written are written at the next look.</summary>
[TestFixture]
public class RunEndingsOverALockedLogTests
{
    private static readonly DateTimeOffset WatchingSince = new(2026, 8, 27, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Missed = WatchingSince.AddHours(1);

    private string _path = null!;

    [SetUp]
    public void SetUp() => _path = Path.Combine(Path.GetTempPath(), $"theseus-runs-{Guid.NewGuid():N}.jsonl");

    [TearDown]
    public void TearDown() => File.Delete(_path);

    [Test]
    public void EndingsThatCouldNotBeWritten_AreWrittenAtTheNextLook_EachOnce_AsFirstMissed()
    {
        RunLog log = new(_path);
        RunEndings endings = new(WatchingSince);
        DateTimeOffset started = WatchingSince.AddMinutes(10);
        log.Append(Run("watched", started));
        endings.Reconcile(log, [new LiveSession(1234, "watched", "work", "Contact forms", "busy", "cli", started)], started.AddMinutes(1));
        endings.Reconcile(log, [], Missed);
        log.Append(Run("from-before", WatchingSince.AddHours(-1)));

        using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            endings.Reconcile(log, [], Missed.AddMinutes(1));
        }

        IReadOnlyList<SessionRun> runs = endings.Reconcile(log, [], Missed.AddMinutes(2));

        Assert.Multiple(() =>
        {
            Assert.That(runs.Select(run => (run.ClaudeSessionId, run.ExitReason, run.EndedUtc)), Is.EqualTo(new (string, SessionExitReason, DateTimeOffset?)[]
            {
                ("watched", SessionExitReason.CrashedOrKilled, Missed),
                ("from-before", SessionExitReason.TheseusWasDown, null),
            }));
            Assert.That(File.ReadAllLines(_path), Has.Length.EqualTo(4), "two runs and one ending each");
        });
    }

    private static SessionRun Run(string session, DateTimeOffset started) => new(Guid.NewGuid(), session, "contact-forms", "work", null,
        SessionLaunchMode.FirstRun, "Do the thing.", "Contact forms", "#208DD7", started, null, null, null, null, SessionExitReason.Unknown);
}
