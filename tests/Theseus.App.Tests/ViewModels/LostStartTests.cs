using System.Windows.Threading;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Persistence;
using Theseus.Model.Links;
using Theseus.Model.Messaging;

namespace Theseus.Tests.ViewModels;

/// <summary>A start that was reported done but opened no session is said on its card and to whoever asked for it.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class LostStartTests
{
    private const string Card = "ledger-export";
    private const string Lead = "ledger-lead";
    private const string Session = "a1b2c3d4-0000-4000-8000-0000000000aa";
    private ShellFixture _fixture = null!;
    private BoardLaunchEventSink _sink = null!;

    private ShellViewModel Shell => _fixture.Shell;

    private WorkstreamCardViewModel OnBoard => Shell.Board.Card(Card)!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 17, 13, 36, 0, TimeSpan.Zero));
        _fixture.Card(Card);
        _fixture.Card(Lead);
        Shell.Refresh();
        LinkBook links = new(new LinkStateStore(Path.Combine(_fixture.Folders.Data, "links.json")), _fixture.Clock);
        Shell.Chains = new ChainsViewModel(links, () => [.. Shell.Board.Cards], () => "briefs", Shell.Refresh, _ => { });
        _sink = new BoardLaunchEventSink(Shell.Board, Dispatcher.CurrentDispatcher, new RunLog(Path.Combine(_fixture.Folders.Data, "ended.jsonl")))
        {
            StartLost = Shell.StartLost,
            InFlight = _fixture.Launcher.InFlight,
        };
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void ClaudeCodeEndingWithAnErrorSecondsAfterASessionsStart_IsSaidOnTheCardAndToThatSession()
    {
        Assert.That(Shell.WorkstreamControl.Start(Card, "More work.", Lead), Is.Null, "the start is reported done");

        Exits(1, TimeSpan.FromSeconds(13));

        const string why = "Claude Code ended with error 1 after 13 s; its tab shows why";
        Assert.Multiple(() =>
        {
            Assert.That(OnBoard.Run.State.Line, Is.EqualTo($"Failed to start: {why}"));
            Assert.That(OnBoard.Run.State.CanStart, Is.True);
            Assert.That(Shell.Chains!.WaitingForYou.StartRefusals.Select(row => (row.Key, row.Reason)), Is.EqualTo(new[] { (Card, why) }));
            Assert.That(_fixture.Stores.CardEvents.For(Card).Last().Text, Is.EqualTo($"Did not start: {why}"));
            Assert.That(Told(Lead), Is.EqualTo(new[] { $"Card {Card}, which you asked to start, did not start after all: {why}." }));
        });
    }

    [Test]
    public void AResumeThatOpensNoSession_IsToldToTheSessionThatAskedForIt()
    {
        Shell.WorkstreamControl.Pause(Card, Lead, null);
        Assert.That(Shell.WorkstreamControl.Resume(Card, "Carry on.", Lead), Is.Null);

        Exits(1, TimeSpan.FromSeconds(13));

        Assert.That(Told(Lead), Has.Length.EqualTo(1));
    }

    [Test]
    public void AStartTheOwnerAllowed_ThatOpensNoSession_IsToldToTheSessionThatAskedForIt()
    {
        string request = Shell.StartRequests.Ask(Card, Lead, "More work.", null).Request.Id;
        Shell.AnswerStartRequest(request, decided: true);

        Exits(1, TimeSpan.FromSeconds(13));

        Assert.That(Told(Lead).Last(), Does.Contain("did not start after all"));
    }

    [Test]
    public void ATabThatNeverRanItsSession_IsToldToTheSessionThatAskedForIt()
    {
        Shell.WorkstreamControl.Start(Card, "More work.", Lead);

        _sink.TicketLapsed(Launched(), Card);
        Pump();

        Assert.That(Told(Lead).Single(), Does.Contain("Windows Terminal opened the tab but never ran the session in it"));
    }

    [Test]
    public void ATabClosedBeforeClaudeCodeRan_IsALostStart()
    {
        Shell.WorkstreamControl.Start(Card, "More work.", Lead);

        string ticket = Launched();
        _sink.ShimConnected(ticket, 1);
        _sink.Disconnected(ticket);
        Pump();

        Assert.That(OnBoard.Run.State.Line, Is.EqualTo("Failed to start: its tab closed before Claude Code ran in it"));
        Assert.That(Told(Lead), Has.Length.EqualTo(1));
    }

    [Test]
    public void ATabClosedWhileItsSessionRan_IsNoLostStart()
    {
        Shell.WorkstreamControl.Start(Card, "More work.", Lead);

        string ticket = Launched();
        _sink.ShimConnected(ticket, 1);
        _sink.Started(ticket, new StartedPayload(Session, 2));
        _sink.Disconnected(ticket);
        Pump();

        Assert.That((Told(Lead).Length, OnBoard.Run.StartFailure), Is.EqualTo((0, (string?)null)));
    }

    [TestCase(0, 13, TestName = "ASessionThatEndsCleanlySoon_IsNoLostStart")]
    [TestCase(1, 600, TestName = "ASessionThatFailsAfterItsWork_IsNoLostStart")]
    public void NotLost(int exitCode, int seconds)
    {
        Shell.WorkstreamControl.Start(Card, "More work.", Lead);

        Exits(exitCode, TimeSpan.FromSeconds(seconds));

        Assert.That((Told(Lead).Length, OnBoard.Run.StartFailure), Is.EqualTo((0, (string?)null)));
    }

    [Test]
    public void TheOwnersOwnLaterStart_OpeningNoSession_IsNotToldToTheSessionThatStartedItBefore()
    {
        Shell.WorkstreamControl.Start(Card, "More work.", Lead);
        Exits(0, TimeSpan.FromMinutes(5));
        Shell.StartCardCommand.Execute(OnBoard);

        Exits(1, TimeSpan.FromSeconds(13));

        Assert.That(_fixture.Runs, Has.Count.EqualTo(2));
        Assert.That(Told(Lead), Is.Empty);
    }

    /// <summary>The ticket of the last launch, expected by the sink as the launcher would have it.</summary>
    private string Launched()
    {
        string[] arguments = [.. _fixture.Processes.Started.Last().Arguments];
        string ticket = arguments[Array.IndexOf(arguments, "--ticket") + 1];
        _sink.Expect(ticket, Card, _fixture.Runs[^1].Id);

        return ticket;
    }

    private void Exits(int code, TimeSpan after)
    {
        string ticket = Launched();
        _sink.ShimConnected(ticket, 1);
        _sink.Started(ticket, new StartedPayload(Session, 2));
        _sink.Exited(ticket, new ExitedPayload(Session, code, (long)after.TotalMilliseconds));
        _sink.Disconnected(ticket);
        Pump();
    }

    private string[] Told(string key) => [.. _fixture.Stores.OwnerEvents.All().Where(told => told.CardKey == key).Select(told => told.Text)];

    private static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
}
