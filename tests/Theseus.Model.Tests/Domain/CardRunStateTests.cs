using Theseus.Model.Domain;

namespace Theseus.Tests.Domain;

/// <summary>
/// A card's run state: Starting until its session runs or fails, Stopping until its process has gone, and in each the
/// action under way is not offered again and the opposite is off.
/// </summary>
[TestFixture]
public class CardRunStateTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 16, 0, 0, TimeSpan.Zero);

    [Test]
    public void APressedStartWhoseTabHasNotReported_IsStarting_WithNeitherStartNorStop()
    {
        CardRunState state = State(SessionLifecycle.NotStarted, launchInFlight: true);

        Assert.That((state.Kind, state.Line, state.CanStart, state.CanStop), Is.EqualTo((CardRunStateKind.Starting, "Starting…", false, false)));
    }

    [Test]
    public void ALaunchingSession_IsStarting_AndSaysWhyStopIsOff()
    {
        CardRunState state = State(SessionLifecycle.Launching);

        Assert.That((state.Kind, state.WhyNoStop), Is.EqualTo((CardRunStateKind.Starting, "Bug fix is starting: Stop is offered once it runs")));
    }

    [TestCase(SessionLifecycle.Running)]
    [TestCase(SessionLifecycle.Idle)]
    [TestCase(SessionLifecycle.NeedsAttention)]
    public void ALiveSession_IsRunning_WithStopOnly(SessionLifecycle lifecycle)
    {
        CardRunState state = State(lifecycle);

        Assert.That((state.Kind, state.Line, state.CanStart, state.CanStop), Is.EqualTo((CardRunStateKind.Running, string.Empty, false, true)));
    }

    [Test]
    public void ALiveSessionAskedToStop_IsStopping_WithNeitherStartNorStop()
    {
        CardRunState state = State(SessionLifecycle.Idle, stopAsked: Now.AddMinutes(-2), stopDetail: "handover written");

        Assert.Multiple(() =>
        {
            Assert.That((state.Kind, state.CanStart, state.CanStop), Is.EqualTo((CardRunStateKind.Stopping, false, false)));
            Assert.That(state.Line, Is.EqualTo("Stopping… handover written"));
            Assert.That(state.WhyNoStop, Is.EqualTo("Bug fix is already stopping"));
            Assert.That(state.WhyNoStart, Is.EqualTo("Bug fix is stopping: Start is offered once its session has ended"));
        });
    }

    [Test]
    public void AStopThatOverrunsItsTime_NamesTheSessionItWaitsOn_AndStaysStopping()
    {
        CardRunState state = State(SessionLifecycle.Running, stopAsked: Now - CardRunState.StopLimit - TimeSpan.FromMinutes(1));

        Assert.That((state.Kind, state.Line), Is.EqualTo((CardRunStateKind.Stopping, "Stopping: waiting on Bug fix to end")));
    }

    [Test]
    public void AStoppedCardWhoseProcessHasGone_IsStopped_WithStartOnly()
    {
        CardRunState state = State(SessionLifecycle.Ended, stopAsked: Now.AddMinutes(-1));

        Assert.That((state.Kind, state.Line, state.CanStart, state.CanStop), Is.EqualTo((CardRunStateKind.Stopped, string.Empty, true, false)));
    }

    [Test]
    public void ACardThatHasEnded_AndIsRefusedItsNextStart_SaysWhy()
    {
        CardRunState state = new CardRunState("a", SessionLifecycle.Ended, false, null, null, "the terminal would not start", DateTimeOffset.UnixEpoch);

        Assert.That(state.Line, Is.EqualTo("Failed to start: the terminal would not start"));
    }

    [Test]
    public void AStartThatNeverReachedItsSession_FailedToStart_NamingWhy_AndOffersStartAgain()
    {
        CardRunState state = State(SessionLifecycle.Ghost, startFailure: "the terminal never ran the session");

        Assert.That((state.Kind, state.Line, state.CanStart), Is.EqualTo((CardRunStateKind.FailedToStart, "Failed to start: the terminal never ran the session", true)));
    }

    [Test]
    public void AFailureOfAnEarlierStart_IsForgottenOnceTheSessionRuns()
    {
        CardRunState state = State(SessionLifecycle.Running, startFailure: "it timed out");

        Assert.That((state.Kind, state.FailureReason), Is.EqualTo((CardRunStateKind.Running, (string?)null)));
    }

    private static CardRunState State(SessionLifecycle lifecycle, bool launchInFlight = false, DateTimeOffset? stopAsked = null,
        string? stopDetail = null, string? startFailure = null) =>
        new("Bug fix", lifecycle, launchInFlight, stopAsked, stopDetail, startFailure, Now);
}
