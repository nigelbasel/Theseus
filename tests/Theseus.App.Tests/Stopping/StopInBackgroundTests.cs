using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Stopping;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Stopping;

/// <summary>Stop reads and writes requests and types into terminals, so the press only shows the card as stopping.</summary>
[TestFixture]
public class StopInBackgroundTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 4, 9, 0, 0, TimeSpan.Zero);
    private const string Session = "11111111-1111-1111-1111-111111111111";

    private readonly List<(Func<Action> Read, TaskCompletionSource<Action> Applies)> _waiting = [];
    private ShellFixture _fixture = null!;
    private WorkstreamCardViewModel _card = null!;
    private int _typed;

    [SetUp]
    public void SetUp()
    {
        _waiting.Clear();
        _typed = 0;
        _fixture = new ShellFixture(Now);
        _fixture.Card("one", Session);
        _fixture.InstallHook();
        _fixture.Stores.TypeInTab = (_, _, _, _) =>
        {
            _typed++;

            return NudgeOutcome.Sent;
        };
        _fixture.Live(Session, "busy", Now.AddMinutes(-5));
        _fixture.Shell.Refresh();
        _card = _fixture.Shell.Board.Card("one")!;
        _fixture.Shell.ReadOffThread = read =>
        {
            TaskCompletionSource<Action> applies = new();
            _waiting.Add((read, applies));

            return applies.Task;
        };
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void APress_ShowsTheCardStopping_BeforeItsRequestIsWritten()
    {
        _fixture.Shell.StopCardCommand.Execute(_card);
        bool shown = _card.StopPending;
        PendingStopRequest? before = _fixture.Stores.StopRequests.Waiting(Session);
        LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.True);
            Assert.That(before, Is.Null);
            Assert.That(_fixture.Stores.StopRequests.Waiting(Session), Is.Not.Null);
            Assert.That(_fixture.Shell.Notice, Is.EqualTo("One session will be asked to write its handoff and exit when its turn ends."));
        });
    }

    [Test]
    public void ASecondPress_WhileTheFirstIsUnderWay_DoesNotCutTheTurnShort()
    {
        _fixture.Shell.StopCardCommand.Execute(_card);
        _fixture.Shell.StopCardCommand.Execute(_card);
        int asked = _waiting.Count;
        LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.EqualTo(1));
            Assert.That(_typed, Is.Zero);
        });
    }

    [Test]
    public void ARequestThatCannotBeWritten_IsSaid_AndTheCardIsNoLongerShownStopping()
    {
        _fixture.Stores.StopRequests = new UnwritableStopRequests(_fixture.Stores.StopRequests);

        _fixture.Shell.StopCardCommand.Execute(_card);
        LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(_fixture.Shell.Notice, Is.EqualTo($"{_card.Title} was not asked to stop: {UnwritableStopRequests.Why}"));
            Assert.That(_fixture.Shell.Board.Card("one")!.StopPending, Is.False);
        });
    }

    private void LandAll()
    {
        while (_waiting.Count > 0)
        {
            (Func<Action> read, TaskCompletionSource<Action> applies) = _waiting[0];
            _waiting.RemoveAt(0);
            applies.SetResult(read());
            _fixture.Dispatcher.RunAll();
        }
    }
}
