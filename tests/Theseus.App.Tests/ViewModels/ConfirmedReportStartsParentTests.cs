using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Abstractions;
using Theseus.Model.Domain;
using Theseus.Model.Links;

namespace Theseus.Tests.ViewModels;

/// <summary>Accepting a report starts its stopped parent in the background, and keeps the parent's pause unless it opens.</summary>
[TestFixture]
public class ConfirmedReportStartsParentTests
{
    private const string Child = "ledger-export";
    private const string Parent = "ledger-lead";
    private const string Session = "11111111-1111-1111-1111-111111111111";
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 13, 36, 0, TimeSpan.Zero);
    private static readonly CardHold BySession = new("another-card", "waiting for the export", Now.AddHours(-1));

    private readonly Queue<(Func<LaunchOutcome> Open, TaskCompletionSource<LaunchOutcome> Opened)> _waiting = [];
    private ShellFixture _fixture = null!;

    private ShellViewModel Shell => _fixture.Shell;

    private WorkstreamCardViewModel Lead => Shell.Board.Card(Parent)!;

    private IReadOnlyList<CardEvent> Starts => [.. _fixture.Stores.CardEvents.For(Parent).Where(each => each.Kind == CardEventKind.Started)];

    [SetUp]
    public void SetUp()
    {
        _waiting.Clear();
        _fixture = new ShellFixture(Now);
        _fixture.Card(Child);
        _fixture.Card(Parent);
        Shell.Refresh();
        Lead.Workstream = (Lead.Workstream with { Project = "ledger" }).WithHold(BySession);
        Shell.Board.Persist(Lead);
        Shell.CardStarts.OffThread = (_, open) =>
        {
            TaskCompletionSource<LaunchOutcome> opened = new();
            _waiting.Enqueue((open, opened));

            return opened.Task;
        };
        Shell.ReportConfirmed(new Link("lk-1", LinkKind.ReportsBack, Child, Parent, Now, Link.MadeOnTheBoard, "REPORT.md"));
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void HistorySaysItWasStarted_OnlyOnceItHasOpened()
    {
        int atThePress = Starts.Count;
        Land(refusal: null);

        Assert.Multiple(() =>
        {
            Assert.That(atThePress, Is.Zero);
            Assert.That(Starts.Select(each => each.Text), Is.EqualTo(new[] { $"Started by your confirming {Shell.Board.Card(Child)!.Title}'s report" }));
            Assert.That(Lead.Workstream.IsPaused, Is.False);
        });
    }

    [Test]
    public void AStartThatFailsLater_PutsItsPauseBack_AndHistoryDoesNotSayItWasStarted()
    {
        Land(refusal: "the terminal would not start");

        Assert.Multiple(() =>
        {
            Assert.That(Lead.Workstream.Hold, Is.EqualTo(BySession));
            Assert.That(Starts, Is.Empty);
            Assert.That(Shell.Notice, Does.Contain(Lead.Title).And.Contain("the terminal would not start"));
        });
    }

    [Test]
    public void APauseTheOwnerSetsWhileItIsStarting_StandsWhenTheStartFails()
    {
        Shell.Board.Change(Parent, now => now.Pause());
        Land(refusal: "the terminal would not start");

        Assert.That(Lead.Workstream is { IsPaused: true, PausedBy: null }, Is.True);
    }

    [Test]
    public void AParentRunningByTheTimeItsStartFails_IsNotPaused()
    {
        Lead.Workstream = Lead.Workstream with { LastSessionId = Session };
        Shell.Board.Persist(Lead);
        _fixture.Live(Session, "idle", Now);
        Shell.Refresh();
        Land(refusal: "the terminal would not start");

        Assert.That((Lead.IsLive, Lead.Workstream.IsPaused), Is.EqualTo((true, false)));
    }

    private void Land(string? refusal)
    {
        (Func<LaunchOutcome> open, TaskCompletionSource<LaunchOutcome> opened) = _waiting.Dequeue();
        opened.SetResult(refusal is null ? open() : new LaunchOutcome(null, refusal, null));
    }
}
