using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Stopping;

namespace Theseus.Tests.ViewModels;

/// <summary>What waits for a card's session is taken with the launch, off the window's thread, and told in its opening.</summary>
[TestFixture]
public class CardStartTellTests
{
    private const string Session = "a1b2c3d4-0000-4000-8000-0000000000aa";
    private static readonly DateTimeOffset Nine = new(2026, 12, 30, 9, 0, 0, TimeSpan.Zero);
    private ShellFixture _fixture = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(Nine);
        _fixture.Card("forms", Session);
        _fixture.Shell.Reconcile.Run();
        _fixture.Stores.Tells.Write(new PendingStopRequest(Session, "forms", "Card forms", "The owner chose A.", Nine, Nine.AddHours(1)));
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void AStart_TakesWhatWaits_WithItsLaunch_NotOnThePress()
    {
        List<Func<LaunchOutcome>> launches = [];
        _fixture.Shell.CardStarts.OffThread = (_, open) =>
        {
            launches.Add(open);

            return new TaskCompletionSource<LaunchOutcome>().Task;
        };

        _fixture.Shell.StartCardCommand.Execute(_fixture.Shell.Board.Card("forms"));
        bool waitsAfterThePress = _fixture.Stores.Tells.Waiting(Session) is not null;
        LaunchOutcome opened = launches.Single()();

        Assert.That((waitsAfterThePress, _fixture.Stores.Tells.Waiting(Session), _fixture.Stores.CarriedAnswers.Of("forms")?.Text, opened.SessionId is not null),
            Is.EqualTo((true, (PendingStopRequest?)null, "The owner chose A.", true)));
    }
}
