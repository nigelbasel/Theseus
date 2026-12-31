using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Abstractions;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Model.Running;

namespace Theseus.Tests.ViewModels;

/// <summary>A press that starts a card gives the window back at once, headless or in a tab, and is applied once the start is made.</summary>
[TestFixture]
public class StartInBackgroundTests
{
    private const string Card = "ledger-export";
    private const string Lead = "ledger-lead";

    private readonly Queue<(Func<LaunchOutcome> Open, TaskCompletionSource<LaunchOutcome> Opened)> _waiting = [];
    private ShellFixture _fixture = null!;

    private ShellViewModel Shell => _fixture.Shell;

    private WorkstreamCardViewModel OnBoard => Shell.Board.Card(Card)!;

    [SetUp]
    public void SetUp()
    {
        _waiting.Clear();
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 17, 13, 36, 0, TimeSpan.Zero));
        _fixture.Card(Card);
        _fixture.Card(Lead);
        Shell.Refresh();
        LinkBook links = new(new LinkStateStore(Path.Combine(_fixture.Folders.Data, "links.json")), _fixture.Clock);
        Shell.Chains = new ChainsViewModel(links, () => [.. Shell.Board.Cards], () => "briefs", Shell.Refresh, _ => { });
        Shell.CardStarts.OffThread = (_, open) =>
        {
            TaskCompletionSource<LaunchOutcome> opened = new();
            _waiting.Enqueue((open, opened));

            return opened.Task;
        };
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void AHeadlessStart_IsMadeInTheBackground()
    {
        List<ProcessStartRequest> started = [];
        _fixture.Launcher.Headless = new HeadlessRunner(new RunLedger(Path.Combine(_fixture.Folders.Data, "ledger.jsonl")), _fixture.Settings.Read, _fixture.Clock,
            (request, _, _) =>
            {
                started.Add(request);

                throw new InvalidOperationException("no process is started");
            }, Path.Combine(_fixture.Folders.Data, "runs"))
        {
            InBackground = work => work(),
        };
        OnBoard.Workstream = OnBoard.Workstream with { RunMode = RunMode.Headless };

        Shell.StartCardCommand.Execute(OnBoard);
        int atThePress = started.Count;
        LandAll();

        Assert.That((atThePress, started.Count), Is.EqualTo((0, 1)));
    }

    [Test]
    public void AllowingAPausedCardsStart_Twice_StartsItOnce()
    {
        string request = Asked();

        Shell.AnswerStartRequest(request, decided: true);
        Shell.AnswerStartRequest(request, decided: true);
        LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(_fixture.Processes.Started, Has.Count.EqualTo(1));
            Assert.That(OnBoard.Workstream.IsPaused, Is.False);
            Assert.That(Shell.StartRequests.Find(request)!.IsPending, Is.False);
        });
    }

    [Test]
    public void AnAllowedStartThatFails_PutsThePauseBack_AndTheRequestStillWaits()
    {
        string request = Asked();

        Shell.AnswerStartRequest(request, decided: true);
        LandAll(refusal: "the terminal would not start");

        Assert.Multiple(() =>
        {
            Assert.That(Shell.Notice, Does.Contain("the terminal would not start").And.Contain("Your pause stands"));
            Assert.That(OnBoard.Workstream.IsPaused, Is.True);
            Assert.That(Shell.StartRequests.Find(request)!.Status, Is.EqualTo(StartRequestStatus.Pending));
        });
    }

    [Test]
    public void AnInstructionWhoseStartFailsLater_IsSaidOnTheBoard()
    {
        string? refusedAtOnce = Shell.StartWith(OnBoard, "More work.", "SentBack");
        int atThePress = _fixture.Processes.Started.Count;
        LandAll(refusal: "the terminal would not start");

        Assert.Multiple(() =>
        {
            Assert.That(refusedAtOnce, Is.Null);
            Assert.That(atThePress, Is.Zero);
            Assert.That(Shell.Notice, Does.Contain(OnBoard.Title).And.Contain("the terminal would not start"));
        });
    }

    private string Asked()
    {
        OnBoard.Workstream = OnBoard.Workstream.Pause();
        Shell.Board.Persist(OnBoard);

        return Shell.StartRequests.Ask(Card, Lead, "More work.", null).Request.Id;
    }

    private void LandAll(string? refusal = null)
    {
        while (_waiting.TryDequeue(out (Func<LaunchOutcome> Open, TaskCompletionSource<LaunchOutcome> Opened) one))
        {
            one.Opened.SetResult(refusal is null ? one.Open() : new LaunchOutcome(null, refusal, null));
        }
    }
}
