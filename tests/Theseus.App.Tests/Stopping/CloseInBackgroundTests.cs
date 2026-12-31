using System.IO;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Stopping;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Stopping;

/// <summary>Typing /exit waits on a terminal, so a session is closed in the background, and only once.</summary>
[TestFixture]
public class CloseInBackgroundTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 4, 9, 0, 0, TimeSpan.Zero);
    private const string Session = "11111111-1111-1111-1111-111111111111";

    private readonly Queue<(Func<Action> Read, TaskCompletionSource<Action> Applies)> _waiting = [];
    private ShellFixture _fixture = null!;
    private NudgeOutcome _lands;
    private int _typed;

    [SetUp]
    public void SetUp()
    {
        _waiting.Clear();
        _typed = 0;
        _lands = NudgeOutcome.TabNotConfirmed;
        _fixture = new ShellFixture(Now);
        _fixture.Stores.TypeInTab = (_, _, _, _) =>
        {
            _typed++;

            return _lands;
        };
        _fixture.Card("one", Session);
        _fixture.Live(Session, "idle", Now.AddMinutes(-30));
        string handoff = Path.Combine(_fixture.Folders.Data, "handoff.md");
        File.WriteAllText(handoff, "Handed over.");
        DateTimeOffset asked = File.GetLastWriteTimeUtc(handoff).AddMinutes(-1);
        _fixture.Stores.StopRequests.Write(new PendingStopRequest(Session, "one", "one", "Stop.", asked, asked.AddYears(20)) { HandoffPath = handoff });
        _fixture.Stores.StopRequests.Claim(Session, asked);
        _fixture.Shell.Refresh();
        _fixture.Shell.ReadOffThread = (_, read) =>
        {
            TaskCompletionSource<Action> applies = new();
            _waiting.Enqueue((read, applies));

            return applies.Task;
        };
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void CloseNow_IsNotOfferedAgain_UntilTheTryItMakesHasComeBack()
    {
        bool offered = Card.CanCloseNow;
        int before = _typed;
        _lands = NudgeOutcome.Sent;
        Card.CloseNowCommand!.Execute(null);
        bool meanwhile = Card.CanCloseNow;
        int atThePress = _typed;
        LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(offered, Is.True);
            Assert.That(meanwhile, Is.False);
            Assert.That(atThePress, Is.EqualTo(before));
            Assert.That(_typed, Is.EqualTo(before + 1));
            Assert.That(_fixture.Stores.StopRequests.Delivered(Session), Is.Null);
        });
    }

    [Test]
    public void CloseNow_PressedTwice_TypesOnce()
    {
        int before = _typed;
        Card.CloseNowCommand!.Execute(null);
        Card.CloseNowCommand!.Execute(null);
        LandAll();

        Assert.That(_typed, Is.EqualTo(before + 1));
    }

    [Test]
    public void ATryThatDoesNotLand_OffersCloseNowAgain()
    {
        Card.CloseNowCommand!.Execute(null);
        LandAll();

        Assert.That(Card.CanCloseNow, Is.True);
    }

    private WorkstreamCardViewModel Card => _fixture.Shell.Board.Card("one")!;

    private void LandAll()
    {
        while (_waiting.TryDequeue(out (Func<Action> Read, TaskCompletionSource<Action> Applies) next))
        {
            next.Applies.SetResult(next.Read());
            _fixture.Dispatcher.RunAll();
        }
    }
}
