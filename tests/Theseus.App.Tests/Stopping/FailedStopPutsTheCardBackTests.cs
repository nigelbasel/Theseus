using Theseus.App.ViewModels;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Stopping;

/// <summary>A stop whose request cannot be saved leaves its card as it was before the press.</summary>
[TestFixture]
public class FailedStopPutsTheCardBackTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 4, 9, 0, 0, TimeSpan.Zero);
    private const string Session = "11111111-1111-1111-1111-111111111111";

    private HeldReads _held = null!;
    private ShellFixture _fixture = null!;

    private ShellViewModel Shell => _fixture.Shell;

    private WorkstreamCardViewModel Card => Shell.Board.Card("one")!;

    [SetUp]
    public void SetUp()
    {
        _held = new HeldReads();
        _fixture = new ShellFixture(Now);
        _fixture.Card("one", Session);
        _fixture.InstallHook();
        _fixture.Live(Session, "busy", Now.AddMinutes(-5));
        Shell.Refresh();
        Shell.ReadOffThread = _held.Run;
        _fixture.Stores.StopRequests = new UnwritableStopRequests(_fixture.Stores.StopRequests);
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void Pause_IsTakenBack_AndTheNoticeSaysWhy()
    {
        Card.PauseCommand!.Execute(null);
        bool pausedAtThePress = Card.Workstream.IsPaused;
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(pausedAtThePress, Is.True);
            Assert.That(Card.Workstream.IsPaused, Is.False);
            Assert.That(Shell.Board.Stored("one")!.IsPaused, Is.False);
            Assert.That(Card.StopPending, Is.False);
            Assert.That(Shell.Notice, Is.EqualTo($"{Card.Title} was not asked to stop: {StopAsking.NotWritten}"));
        });
    }

    [Test]
    public void APause_WhileAnEarlierStopIsUnderWay_IsTakenBackWhenThatStopFails()
    {
        Shell.StopCardCommand.Execute(Card);
        Card.PauseCommand!.Execute(null);
        bool pausedAtThePress = Card.Workstream.IsPaused;
        _held.LandAll();

        Assert.That((pausedAtThePress, Card.Workstream.IsPaused), Is.EqualTo((true, false)));
    }

    [Test]
    public void TheMenusPause_IsTakenBack()
    {
        Card.MenuPauseCommand!.Execute(null);
        bool pausedAtThePress = Card.Workstream.IsPaused;
        _held.LandAll();

        Assert.That((pausedAtThePress, Card.Workstream.IsPaused), Is.EqualTo((true, false)));
    }
}
