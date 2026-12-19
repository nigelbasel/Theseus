using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Stopping;

namespace Theseus.Tests.Projects;

/// <summary>A stopped project lists each card whose session has not ended, with why.</summary>
[TestFixture]
public class UnstoppedCardTests
{
    [TestCase(SessionLifecycle.Launching, null, "Still opening")]
    [TestCase(SessionLifecycle.Running, null, "Not asked to stop yet")]
    [TestCase(SessionLifecycle.Running, StopStage.Asked, "Working: it stops when its turn ends")]
    [TestCase(SessionLifecycle.Idle, StopStage.Asked, "Idle: asked to stop")]
    [TestCase(SessionLifecycle.NeedsAttention, StopStage.Asked, "Waiting for an answer")]
    [TestCase(SessionLifecycle.Running, StopStage.HandedOver, "Writing its handover")]
    [TestCase(SessionLifecycle.Idle, StopStage.ExitFailed, "Handed over, but it did not close")]
    public void ACardWithASession_SaysWhyItHasNotStopped(SessionLifecycle lifecycle, StopStage? stage, string why)
    {
        Assert.That(new UnstoppedCard("a", "A", lifecycle, stage).Why, Does.StartWith(why));
    }

    [TestCase(SessionLifecycle.NotStarted)]
    [TestCase(SessionLifecycle.Ended)]
    [TestCase(SessionLifecycle.Ghost)]
    public void ACardWithNoSession_IsNotListed(SessionLifecycle lifecycle)
    {
        Assert.That(new UnstoppedCard("a", "A", lifecycle, null).Why, Is.Null);
    }

    [Test]
    public void ACardStillOpening_OffersNoStopNow_SinceThereIsNothingToAskYet()
    {
        Assert.That(new UnstoppedCard("a", "A", SessionLifecycle.Launching, null).CanStopNow, Is.False);
    }
}
