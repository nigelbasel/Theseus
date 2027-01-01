using Theseus.App.ViewModels;
using Theseus.Model.Stopping;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Stopping;

/// <summary>Leaving the sessions an earlier run had asked to stop withdraws their requests in the background, once, and still asks when it fails.</summary>
[TestFixture]
public class LeavingStopsInBackgroundTests
{
    private const string Session = "11111111-2222-3333-4444-555555555555";

    private HeldReads _held = null!;
    private ShellFixture _fixture = null!;

    private ShellViewModel Shell => _fixture.Shell;

    [SetUp]
    public void SetUp()
    {
        _held = new HeldReads();
        _fixture = ShellFixture.LeftStopping(new DateTimeOffset(2026, 12, 17, 13, 36, 0, TimeSpan.Zero), Session);
        _fixture.Card("one", Session);
        _fixture.Live(Session, "idle", _fixture.Clock.UtcNow.AddMinutes(-30));
        Shell.Refresh();
        Shell.ReadOffThread = _held.Run;
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void LeavingThem_PressedTwice_WithdrawsTheRequestOnce_InTheBackground()
    {
        Shell.AbandonStopsCommand.Execute(null);
        Shell.AbandonStopsCommand.Execute(null);
        bool isAskedAtThePress = Shell.HasUnconfirmedStops && _fixture.Stores.StopRequests.Delivered(Session) is not null;
        int underWay = _held.Waiting;
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(isAskedAtThePress, Is.True);
            Assert.That(underWay, Is.EqualTo(1));
            Assert.That(_fixture.Stores.StopRequests.Delivered(Session), Is.Null);
            Assert.That(Shell.HasUnconfirmedStops, Is.False);
            Assert.That(Shell.Notice, Is.EqualTo("Left it running."));
        });
    }

    [Test]
    public void ARequestThatCannotBeWithdrawn_IsSaid_AndTheQuestionStays()
    {
        string request = StopRequestPath.For(_fixture.Folders.StopRequests, Session, StopRequestPath.DeliveredFolder)
            ?? throw new InvalidOperationException("The session has no request path");
        Shell.AbandonStopsCommand.Execute(null);

        using (new FileStream(request, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            _held.LandAll();
        }

        Assert.Multiple(() =>
        {
            Assert.That(Shell.Notice, Is.EqualTo("The sessions' stops could not be withdrawn: a request could not be removed"));
            Assert.That(Shell.HasUnconfirmedStops, Is.True);
        });
    }
}
