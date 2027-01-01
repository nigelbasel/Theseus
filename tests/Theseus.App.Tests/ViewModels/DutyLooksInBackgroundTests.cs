using Theseus.App.ViewModels;
using Theseus.Model.Duties;
using Theseus.Model.Stopping;

namespace Theseus.Tests.ViewModels;

/// <summary>Run now gives the window back at once: what waits for the cards' sessions is read in the background.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[NonParallelizable]
public class DutyLooksInBackgroundTests
{
    private const string Card = "ledger-export";
    private const string Session = "11111111-1111-1111-1111-111111111111";
    private static readonly DateTimeOffset Nine = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private HeldReads _held = null!;
    private ShellFixture _fixture = null!;
    private DutiesViewModel _window = null!;

    private ShellViewModel Shell => _fixture.Shell;

    [SetUp]
    public void SetUp()
    {
        _held = new HeldReads();
        _fixture = new ShellFixture(Nine);
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void RunNow_GivesNothingUntilTheFilesAreRead_ThenSaysWhatItGave()
    {
        Open(session: null);

        _window.RunNowCommand.Execute(null);
        (int started, string said, string busy) = (_fixture.Processes.Started.Count, _window.Notice, Shell.BusyLine.Text);
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(started, Is.Zero);
            Assert.That(said, Is.EqualTo("Run now: looking at Check in…"));
            Assert.That(busy, Is.EqualTo("Looking at the duties…"));
            Assert.That(_fixture.Processes.Started, Has.Count.EqualTo(1));
            Assert.That(_window.Notice, Does.Contain("Check in was given to"));
        });
    }

    [Test]
    public void RunNow_OnASessionAskedToStop_WaitsForItsHandover()
    {
        Open(Session);
        _fixture.Stores.StopRequests.Write(new PendingStopRequest(Session, Card, Card, "Stop.", Nine, Nine.AddHours(12)));

        _window.RunNowCommand.Execute(null);
        _held.LandAll();

        Assert.That(_window.Notice, Does.Contain("it waits: its session is handing over"));
    }

    [Test]
    public void RunNow_OnASessionWithAnInstructionStillWaiting_WaitsForItToBeTaken()
    {
        Open(Session);
        _fixture.Stores.Tells.Write(new PendingStopRequest(Session, Card, Card, "Carry on.", Nine, Nine.AddHours(1)));

        _window.RunNowCommand.Execute(null);
        _held.LandAll();

        Assert.That(_window.Notice, Does.Contain("it waits: its last instruction is not yet taken up"));
    }

    [Test]
    public void ALookWhoseFilesWereReadBeforeAnotherLook_ReadsThemAgain()
    {
        Open(session: null);
        _window.RunNowCommand.Execute(null);
        _window.RunNowCommand.Execute(null);

        _held.LandOne();
        int before = _held.Waiting;
        _held.LandOne();
        int after = _held.Waiting;
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(after, Is.EqualTo(before), "what landed was asked for again");
            Assert.That(_held.Waiting, Is.Zero);
            Assert.That(_fixture.Processes.Started, Has.Count.EqualTo(1), "the run is given once");
        });
    }

    private void Open(string? session)
    {
        _fixture.Card(Card, session);

        if (session is not null)
        {
            _fixture.Live(session, "idle", Nine.AddMinutes(-5));
        }

        Shell.Refresh();
        DutyBook book = new(new DutyStore(Path.Combine(_fixture.Folders.Data, "duties.json")), _fixture.Clock, TimeZoneInfo.Utc);
        book.Set(Card, "Check in", "Say how it went.", DutyCadence.Every(TimeSpan.FromMinutes(5)), DutyEnd.Never, null);
        Shell.Duties = book;
        Shell.ShowDutiesWindow = window => _window = window;
        Shell.OpenDutiesCommand.Execute(null);
        _window.Rows.Single().IsTicked = true;
        Shell.ReadOffThread = _held.Run;
    }
}
