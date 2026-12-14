using Theseus.Model.Stopping;

namespace Theseus.Tests.Stopping;

[TestFixture]
public class IdleSpellTests
{
    private static readonly DateTimeOffset Started = new(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Idle = Started.AddHours(1);

    [Test]
    public void ASession_IsLeftAlone_UntilItHasBeenIdleForThirtyMinutes()
    {
        Assert.That(Decide(woken: null, Idle.AddMinutes(29)), Is.Null);
        Assert.That(Decide(woken: null, Idle.AddMinutes(30)), Is.EqualTo(IdleStep.Wake));
    }

    [Test]
    public void ASessionStillIdleThirtyMinutesAfterItsWake_IsAskedToStop()
    {
        DateTimeOffset woken = Idle.AddMinutes(-2);

        Assert.That(Decide(woken, woken.AddMinutes(31)), Is.Null, "it answered, and went idle again less than thirty minutes ago");
        Assert.That(Decide(woken, Idle.AddMinutes(30)), Is.EqualTo(IdleStep.AskToStop));
    }

    [Test]
    public void ASessionThatNeverTookItsWake_IsGivenThirtyMinutes_ThenAskedToStop()
    {
        DateTimeOffset woken = Idle.AddMinutes(30);

        Assert.That(Decide(woken, woken.AddMinutes(29)), Is.Null);
        Assert.That(Decide(woken, woken.AddMinutes(30)), Is.EqualTo(IdleStep.AskToStop));
    }

    [Test]
    public void ASessionThatWorkedOnAfterItsWake_OrWasStartedAgain_IsWokenAfresh()
    {
        Assert.That(Decide(Idle.AddMinutes(-11), Idle.AddMinutes(30)), Is.EqualTo(IdleStep.Wake));
        Assert.That(Decide(Started.AddMinutes(-1), Idle.AddMinutes(30)), Is.EqualTo(IdleStep.Wake));
    }

    private static IdleStep? Decide(DateTimeOffset? woken, DateTimeOffset now) =>
        new IdleSpell(Idle, Started, woken).Next(now);
}
