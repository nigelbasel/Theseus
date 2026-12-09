using Theseus.Model.Domain;
using Theseus.Model.Launching;
using Theseus.Model.Projects;
using Theseus.Model.Settings;

namespace Theseus.Tests.Launching;

[TestFixture]
public class StartRecheckTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 9, 9, 0, 0, TimeSpan.Zero);
    private static readonly TheseusSettings Open = TheseusSettings.Default;

    [Test]
    public void ACardStillIdleOpenAndUnmarked_CanStillStart() =>
        Assert.That(new StartRecheck(() => Open).WhyNotNow(Card(), false), Is.Null);

    [Test]
    public void ACardNoLongerOnTheBoard_CannotStart() =>
        Assert.That(new StartRecheck(() => Open).WhyNotNow(null, false), Is.EqualTo("it is no longer on the board"));

    [Test]
    public void ACardAlreadyRunning_CannotStart() =>
        Assert.That(new StartRecheck(() => Open).WhyNotNow(Card(), true), Is.EqualTo("it is already running"));

    [Test]
    public void AnArchivedCard_CannotStart() =>
        Assert.That(new StartRecheck(() => Open).WhyNotNow(Card().Archive(), false), Is.EqualTo("it was archived"));

    [Test]
    public void ACardWhoseProjectWasClosed_CannotStart()
    {
        TheseusSettings closed = ProjectClosures.Close(Open, "alpha", new ProjectClosure(ProjectClosureKind.Closed, Nine));

        Assert.That(new StartRecheck(() => closed).WhyNotNow(Card() with { Project = "alpha" }, false), Is.EqualTo("its project was closed"));
    }

    [Test]
    public void APausedOrBlockedCard_CannotStart()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new StartRecheck(() => Open).WhyNotNow(Card().WithHold(CardHold.ByOwner), false), Is.EqualTo("it was paused or blocked meanwhile"));
            Assert.That(new StartRecheck(() => Open).WhyNotNow(Card() with { IsBlocked = true }, false), Is.EqualTo("it was paused or blocked meanwhile"));
        });
    }

    private static Workstream Card() =>
        new("card", "Card", "#208DD7", false, @"C:\work", [], "Carry on.", 0, "New", false, false, false, null, [], null, Nine);
}
