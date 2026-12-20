using Theseus.Model.Domain;
using Theseus.Model.Sessions;

namespace Theseus.Tests.Sessions;

[TestFixture]
public class CardRunsTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 26, 18, 0, 0, TimeSpan.Zero);

    [Test]
    public void Of_GivesEachCardOnlyItsOwnRuns_InTheOrderTheLogHasThem()
    {
        SessionRun first = Run("alpha", Now.AddHours(-3));
        SessionRun other = Run("beta", Now.AddHours(-2));
        SessionRun second = Run("alpha", Now.AddHours(-1));

        CardRuns runs = new CardRuns([first, other, second]);

        Assert.That(runs.For("alpha"), Is.EqualTo(new[] { first, second }));
    }

    [Test]
    public void For_MatchesTheCardKeyTheWayTheFileSystemDoes()
    {
        SessionRun run = Run("tailhawk", Now);

        Assert.That(new CardRuns([run]).For("TailHawk"), Is.EqualTo(new[] { run }));
    }

    [Test]
    public void For_ACardWithNoRuns_IsEmpty()
    {
        Assert.That(new CardRuns([Run("alpha", Now)]).For("beta"), Is.Empty);
    }

    [Test]
    public void For_ACardsOwnRuns_GiveTheSameLifecycleAsEveryRun()
    {
        IReadOnlyList<SessionRun> all = [Run("alpha", Now.AddDays(-2)), Run("beta", Now.AddHours(-1)), Run("alpha", Now.AddHours(-4))];

        Assert.That(CardLifecycle.For("alpha", null, isLive: false, new CardRuns(all).For("alpha"), Now),
            Is.EqualTo(CardLifecycle.For("alpha", null, isLive: false, all, Now)));
    }

    [Test]
    public void LastOpen_IsTheLatestEnding_OrTheStartOfARunNeverSeenToEnd()
    {
        SessionRun ended = Run("alpha", Now.AddHours(-3));
        SessionRun unseen = Run("beta", Now.AddHours(-2)) with { EndedUtc = null };
        CardRuns runs = new CardRuns([ended, Run("alpha", Now.AddHours(-9)), unseen]);

        Assert.Multiple(() =>
        {
            Assert.That(runs.LastOpenUtc("alpha"), Is.EqualTo(ended.EndedUtc));
            Assert.That(runs.LastOpenUtc("beta"), Is.EqualTo(unseen.StartedUtc));
            Assert.That(runs.LastOpenUtc("gamma"), Is.Null);
        });
    }

    private static SessionRun Run(string key, DateTimeOffset started) =>
        new(Guid.NewGuid(), $"session-{key}", key, "folder", null, SessionLaunchMode.Resume, "Carry on.", key, "#208DD7", started,
            started.AddMinutes(30), 1, 2, null, SessionExitReason.ClosedCleanly);
}
