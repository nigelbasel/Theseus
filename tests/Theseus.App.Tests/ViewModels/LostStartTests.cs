using System.Windows.Threading;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Persistence;
using Theseus.Model.Running;
using Theseus.Model.Links;
using Theseus.Model.Messaging;
using Theseus.Model.Sessions;
using Theseus.Model.Stopping;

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
        _sink = new BoardLaunchEventSink(Shell.Board, Dispatcher.CurrentDispatcher, new RunLog(Path.Combine(_fixture.Folders.Data, "ended.jsonl")),
            new ResumePoint(_fixture.Plans))
        {
            StartLost = Shell.StartLost,
            SessionReplaced = Shell.CarriedAnswers.Replaced,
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

        Assert.That(OnBoard.Run.State.Line, Is.EqualTo("Failed to start: its tab closed before a session opened in it"));
        Assert.That(Told(Lead), Has.Length.EqualTo(1));
    }

    [Test]
    public void ATabClosedOnAQuestionAskedBeforeItsSessionOpened_IsALostStart()
    {
        Shell.WorkstreamControl.Start(Card, "More work.", Lead);

        string ticket = Launched();
        _sink.ShimConnected(ticket, 1);
        _sink.Started(ticket, new StartedPayload(Session, 2));
        _sink.Disconnected(ticket);
        Pump();

        Assert.That(Told(Lead).Single(), Does.Contain("its tab closed before a session opened in it"));
    }

    [Test]
    public void ARefreshReadBeforeTheStartFailed_LeavesTheReasonOnTheCard()
    {
        Shell.WorkstreamControl.Start(Card, "More work.", Lead);
        Exits(1, TimeSpan.FromSeconds(13));

        OnBoard.Run.Lifecycle = SessionLifecycle.Running;
        Shell.Refresh();

        Assert.That(OnBoard.Run.State.Line, Does.StartWith("Failed to start: "));
    }

    [Test]
    public void ASecondStartWhileTheFirstIsUnderWay_LeavesTheFirstOnesSessionToBeTold_AndIsNoFailureOfTheCard()
    {
        Shell.WorkstreamControl.Start(Card, "More work.", Lead);
        string ticket = Launched();

        Shell.Board.Card(Card)!.Run.IsLaunchInFlight = false;
        Assert.That(Shell.WorkstreamControl.Start(Card, "Again.", Lead), Does.Contain("is already starting"));
        Assert.Multiple(() =>
        {
            Assert.That(Shell.Chains!.WaitingForYou.StartRefusals, Is.Empty);
            Assert.That(Told(Lead), Is.Empty);
        });

        _sink.TicketLapsed(ticket, Card);
        Pump();

        Assert.That(Told(Lead), Has.Length.EqualTo(1));
    }

    [Test]
    public void ALaterStartThatIsHeldBack_DoesNotSayTheOneUnderWayFailed()
    {
        Shell.WorkstreamControl.Start(Card, "More work.", Lead);
        string ticket = Launched();

        _fixture.HasClaudeCode = false;
        Assert.That(Shell.WorkstreamControl.Start(Card, "Again.", Lead), Does.Contain("could not be found"));
        Assert.That(Told(Lead), Is.Empty);

        _sink.TicketLapsed(ticket, Card);
        Pump();
        Assert.That(Told(Lead), Has.Length.EqualTo(1));
    }

    [Test]
    public void ASessionSeenRunningAfterALostStart_EndsTheFailure()
    {
        Shell.WorkstreamControl.Start(Card, "More work.", Lead);
        Exits(1, TimeSpan.FromSeconds(13));

        _fixture.Clock.UtcNow += TimeSpan.FromMinutes(5);
        Opens();
        Shell.Refresh();

        Assert.Multiple(() =>
        {
            Assert.That(OnBoard.Run.State.Line, Does.Not.Contain("Failed to start"));
            Assert.That(Shell.Chains!.WaitingForYou.StartRefusals, Is.Empty);
        });
    }

    [Test]
    public void ClaudeCodeClosedCleanlyBeforeItsSessionOpened_IsALostStart()
    {
        Shell.WorkstreamControl.Start(Card, "More work.", Lead);

        Exits(0, TimeSpan.FromSeconds(20));

        Assert.That(Told(Lead).Single(), Does.Contain("Claude Code was closed before a session opened in it"));
    }

    [Test]
    public void AHeadlessRunThatCouldNotStart_IsSaidOnTheCardAndToTheSessionThatAskedForIt()
    {
        Shell.WorkstreamControl.Start(Card, "More work.", Lead);
        _fixture.Launcher.InFlight.Ended(Launched());

        new HeadlessStarts((key, why) => Shell.StartLost(key, why), Shell.CarriedAnswers.Ended, work => work()).Refused(Card, "its budget is spent.");

        Assert.Multiple(() =>
        {
            Assert.That(OnBoard.Run.State.Line, Is.EqualTo("Failed to start: its budget is spent"));
            Assert.That(Told(Lead), Is.EqualTo(new[] { $"Card {Card}, which you asked to start, did not start after all: its budget is spent." }));
        });
    }

    [TestCase(RunOutcome.FailedStart, 600, false, true, TestName = "AHeadlessRunWithNoSession_IsALostStart")]
    [TestCase(RunOutcome.Crashed, 13, false, true, TestName = "AHeadlessRunThatCrashesAtOnce_IsALostStart")]
    [TestCase(RunOutcome.Crashed, 600, false, false, TestName = "AHeadlessRunThatCrashesAfterItsWork_IsNoLostStart")]
    [TestCase(RunOutcome.Completed, 13, false, false, TestName = "AShortHeadlessRun_IsNoLostStart")]
    [TestCase(RunOutcome.FailedStart, 13, true, false, TestName = "AHandoffRunThatDoesNotStart_IsNoLostStart")]
    public void HeadlessRunEnded(RunOutcome outcome, int seconds, bool isHandoffRun, bool isLost)
    {
        List<string> lost = [];
        DateTimeOffset start = _fixture.Clock.UtcNow;

        new HeadlessStarts((key, why) => lost.Add($"{key}: {why}"), _ => { }, work => work()).Ended(new RunRecord(Guid.NewGuid(), Card, null, Session,
            RunReason.Owner, start, start.AddSeconds(seconds), outcome, null, default!) { Error = "no session began", IsHandoffRun = isHandoffRun });

        Assert.That(lost, Is.EqualTo(isLost ? new[] { $"{Card}: its headless run failed as it began: no session began" } : []));
    }

    [Test]
    public void ATabClosedWhileItsSessionRan_IsNoLostStart()
    {
        Shell.WorkstreamControl.Start(Card, "More work.", Lead);
        Opens();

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
        Opens();

        Exits(exitCode, TimeSpan.FromSeconds(seconds));

        Assert.That((Told(Lead).Length, OnBoard.Run.StartFailure), Is.EqualTo((0, (string?)null)));
    }

    [Test]
    public void TheOwnersOwnLaterStart_OpeningNoSession_IsNotToldToTheSessionThatStartedItBefore()
    {
        Shell.WorkstreamControl.Start(Card, "More work.", Lead);
        Opens();
        Exits(0, TimeSpan.FromMinutes(5));
        Shell.StartCardCommand.Execute(OnBoard);

        Exits(1, TimeSpan.FromSeconds(13));

        Assert.That(_fixture.Runs, Has.Count.EqualTo(2));
        Assert.That(Told(Lead), Is.Empty);
    }

    [TestCase(false, TestName = "AnAnswerTakenByATabThatFails_GoesWithTheNextStart")]
    [TestCase(true, TestName = "AnAnswerTakenByAHeadlessRunThatIsRefused_GoesWithTheNextStart")]
    public void AnAnswerTakenByALostStart(bool isHeadless)
    {
        StartsWithAnAnswer();
        Assert.That(Waiting(), Is.Null, "the first start took it");
        _fixture.Clock.UtcNow += TimeSpan.FromHours(isHeadless ? 1 : 0);

        if (isHeadless)
        {
            _fixture.Launcher.InFlight.Ended(Launched());
            new HeadlessStarts((key, why) => Shell.StartLost(key, why), Shell.CarriedAnswers.Ended, work => work()).Refused(Card, "its budget is spent.");
        }
        else
        {
            Exits(1, TimeSpan.FromSeconds(13));
        }

        Assert.That(Waiting(), Is.EqualTo(Answer));
        string? toldToTheNext = null;
        _fixture.Launcher.BranchRulesFor = opened =>
        {
            toldToTheNext = opened.StartInstruction;

            return null;
        };
        Shell.StartCardCommand.Execute(OnBoard);

        Assert.Multiple(() =>
        {
            Assert.That(_fixture.Runs, Has.Count.EqualTo(2));
            Assert.That(Waiting(), Is.Null, "the next start took it");
            Assert.That(toldToTheNext, Does.Contain(Answer));
        });
    }

    [Test]
    public void AnAnswerASessionHasRead_DoesNotWaitAgain_WhenItsTabCloses()
    {
        StartsWithAnAnswer();
        Opens();
        _fixture.Clock.UtcNow += TimeSpan.FromHours(1);

        Closes(Launched());

        Assert.That(Waiting(), Is.Null);
    }

    [Test]
    public void AnAnswerASessionHasRead_DoesNotWaitAgain_WhenALaterRunOfItsCardFails()
    {
        StartsWithAnAnswer();
        Opens();
        _fixture.Launcher.InFlight.Ended(Launched());
        _fixture.Clock.UtcNow += TimeSpan.FromDays(2);
        Shell.Refresh();
        RunRequestOutcome requested = Shell.Request(new RunRequest(Card, RunReason.Owner, "the test"));
        Assert.That(requested, Is.Not.InstanceOf<RunRefused>(), () => requested.ToString());

        Shell.StartLost(Card, "its budget is spent");

        Assert.That(Waiting(), Is.Null);
    }

    [Test]
    public void AnAnswerTakenByASessionKilledSecondsAfterItOpened_WaitsAgain()
    {
        StartsWithAnAnswer();
        Opens();

        Closes(Launched());

        Assert.That(Waiting(), Is.EqualTo(Answer));
    }

    [Test]
    public void ASessionOpenedAgainUnderAnotherId_IsStillItsCards_AfterARefresh()
    {
        StartsWithAnAnswer();

        _sink.Reminted(Launched(), new RemintedPayload(OnBoard.Workstream.LastSessionId!, Minted, "Resume exited 1."));
        Pump();
        Shell.Refresh();

        Assert.That(OnBoard.Workstream.LastSessionId, Is.EqualTo(Minted));
    }

    [Test]
    public void AnAnswerTakenByALostStart_WaitsForTheNext_WhenTheBoardShowsTheArchive()
    {
        StartsWithAnAnswer();
        string opened = OnBoard.Workstream.LastSessionId!;
        Assert.That(opened, Is.Not.EqualTo(Session));
        Shell.Board.ShowArchived = true;

        Exits(1, TimeSpan.FromSeconds(13));

        Assert.That(_fixture.Stores.Tells.Waiting(opened)?.Text, Is.EqualTo(Answer));
    }

    [Test]
    public void AnAnswerTakenByASessionOpenedAgain_WaitsForTheNext_WhenTheBoardShowsTheArchive()
    {
        StartsWithAnAnswer();
        string ticket = Launched();
        string opened = OnBoard.Workstream.LastSessionId!;
        Shell.Board.ShowArchived = true;

        _sink.Reminted(ticket, new RemintedPayload(opened, Minted, "Resume exited 1."));
        _sink.Exited(ticket, new ExitedPayload(Minted, 1, 9000));
        Pump();
        Shell.Board.ShowArchived = false;

        Assert.That((OnBoard.Workstream.LastSessionId, Waiting()), Is.EqualTo((opened, Answer)));
    }

    [Test]
    public void WhatWaited_GoesToTheSessionARequestedRunOpens()
    {
        Shell.Board.RememberSession(Card, Session);
        LeaveAnAnswer();

        Shell.Request(new RunRequest(Card, RunReason.Owner, "the test"));

        Assert.That(OnBoard.Workstream.LastSessionId, Is.Not.EqualTo(Session));
        Assert.That(Waiting(), Is.EqualTo(Answer));
    }

    [Test]
    public void WhatCameWhileASessionWasDying_WaitsForTheOneOpenedInItsPlace()
    {
        Shell.Board.RememberSession(Card, Session);
        Shell.StartCardCommand.Execute(OnBoard);
        LeaveAnAnswer();

        _sink.Reminted(Launched(), new RemintedPayload(Session, Minted, "Resume exited 1."));
        Pump();

        Assert.That((OnBoard.Workstream.LastSessionId, Waiting()), Is.EqualTo((Minted, Answer)));
    }

    [TestCase(true, TestName = "AnAnswerTakenByASessionOpenedAgainUnderAnotherId_WaitsAgain_WhenThatFails")]
    [TestCase(false, TestName = "AnAnswerTakenByASessionOpenedAgainUnderAnotherId_WaitsAgain_WhenItsTabClosesOnAQuestion")]
    public void AnAnswerTakenByAReplacedSession(bool isFailure)
    {
        StartsWithAnAnswer();
        string ticket = Launched();
        string died = OnBoard.Workstream.LastSessionId!;
        _sink.ShimConnected(ticket, 1);
        Opens();
        _sink.Reminted(ticket, new RemintedPayload(died, Minted, "Resume exited 1."));
        Pump();
        _fixture.Clock.UtcNow += TimeSpan.FromMinutes(isFailure ? 0 : 30);

        if (isFailure)
        {
            _sink.Exited(ticket, new ExitedPayload(Minted, 1, 9000));
            Pump();
        }
        else
        {
            Closes(ticket);
        }

        Assert.That(OnBoard.Run.StartFailure, Is.Not.Null);
        Shell.Refresh();
        Assert.That((OnBoard.Workstream.LastSessionId, Waiting()), Is.EqualTo((died, Answer)), "its next start resumes the conversation");
    }

    [Test]
    public void ASessionReplacedBeforeItsStartIsHeardOf_StaysReplaced()
    {
        TaskCompletionSource<Func<LaunchOutcome>> opening = new();
        Shell.CardStarts.OffThread = async open => (await opening.Task)();
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        StartsWithAnAnswer();
        Shell.Board.RememberSession(Card, Minted);
        Shell.CarriedAnswers.Replaced(Card, Session, Minted);
        WritesATranscript(Minted);

        opening.SetResult(() => new LaunchOutcome(Session, null, null));
        Pump();

        Assert.That(OnBoard.Workstream.LastSessionId, Is.EqualTo(Minted));
        Shell.StartLost(Card, "Claude Code ended with error 1");
        Assert.That(Waiting(), Is.EqualTo(Answer));
    }

    [Test]
    public void ASessionOpenedAgain_ThatWroteATranscript_StaysItsCards_WhenItEnds()
    {
        StartsWithAnAnswer();
        string ticket = Launched();
        _sink.Reminted(ticket, new RemintedPayload(OnBoard.Workstream.LastSessionId!, Minted, "Resume exited 1."));
        WritesATranscript(Minted);

        _sink.Exited(ticket, new ExitedPayload(Minted, 1, 9000));
        Pump();
        Shell.Refresh();

        Assert.That((OnBoard.Workstream.LastSessionId, Waiting()), Is.EqualTo((Minted, Answer)));
    }

    [Test]
    public void AnAnswerGivenWhileItsCardIsOpening_WaitsForTheSessionThatOpens()
    {
        TaskCompletionSource<Func<LaunchOutcome>> opening = new();
        Shell.CardStarts.OffThread = async open => (await opening.Task)();
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        Shell.Board.RememberSession(Card, Session);
        Shell.StartCardCommand.Execute(OnBoard);
        LeaveAnAnswer();

        Shell.StartCardCommand.Execute(OnBoard);
        opening.SetResult(() => new LaunchOutcome(Minted, null, null));
        Pump();

        Assert.That((OnBoard.Workstream.LastSessionId, Waiting()), Is.EqualTo((Minted, Answer)));
    }

    private const string Minted = "a1b2c3d4-0000-4000-8000-0000000000bb";
    private const string Answer = "The user answered on the board: use the second folder.";

    [Test]
    public void AnAnswerTakenByAHeadlessRunThatNeverBegan_WaitsAgain_AsItIsStopped()
    {
        StartsWithAnAnswer();

        Shell.CarriedAnswers.NeverBegan(Card);

        Assert.That(Waiting(), Is.EqualTo(Answer));
    }

    [Test]
    public void AHeadlessRunOpenedInATabAsItStarts_GivesItsAnswerToTheTab()
    {
        HeadlessRunner runner = new(new RunLedger(Path.Combine(_fixture.Folders.Data, "ledger.jsonl")), _fixture.Settings.Read, _fixture.Clock,
            (_, _, _) => throw new InvalidOperationException("no process is started"), Path.Combine(_fixture.Folders.Data, "runs"))
        {
            NeverBegan = Shell.CarriedAnswers.NeverBegan,
            InBackground = _ => { },
        };
        (Shell.Headless, _fixture.Launcher.Headless) = (runner, runner);
        Shell.RunHeadlessCommand.Execute(OnBoard);
        StartsWithAnAnswer();
        Assert.That((runner.Holds(Card), Waiting()), Is.EqualTo((true, (string?)null)), "the run took it, and is starting");
        string? told = null;
        _fixture.Launcher.BranchRulesFor = opened =>
        {
            told = opened.StartInstruction;

            return null;
        };

        Shell.OpenInTabCommand.Execute(OnBoard);
        Pump();

        Assert.That(runner.Holds(Card), Is.True, "its slot is not yet free");
        Assert.That(told, Does.Contain(Answer));
    }

    [TestCase(RunOutcome.Completed, 0, null, TestName = "AnAnswerAShortRunFinishedWith_WasRead")]
    [TestCase(RunOutcome.Interrupted, 500, null, TestName = "AnAnswerARunAnsweredBeforeItWasInterrupted_WasRead")]
    [TestCase(RunOutcome.Interrupted, 0, Answer, TestName = "AnAnswerARunHadNoTimeToRead_WaitsAgain")]
    public void AnAnswerTakenByARunThatEnded(RunOutcome outcome, int tokens, string? waiting)
    {
        StartsWithAnAnswer();

        Ends(outcome, tokens, _fixture.Clock.UtcNow);

        Assert.That(Waiting(), Is.EqualTo(waiting));
        Assert.That(_fixture.Stores.CarriedAnswers.Of(Card), Is.Null, "nothing is left to give it again after a restart");
    }

    [Test]
    public void ARunFromBeforeARestart_HeardOfAfterTheNextStart_DoesNotSettleWhatThatCarries()
    {
        StartsWithAnAnswer();

        Ends(RunOutcome.CutShort, 500, _fixture.Clock.UtcNow - TimeSpan.FromHours(1));

        Assert.That(_fixture.Stores.CarriedAnswers.Of(Card), Is.Not.Null);
    }

    [Test]
    public void AnAnswerTakenByASessionThatOpenedLongAfterItsLaunch_WaitsAgain_WhenItIsKilledSecondsLater()
    {
        StartsWithAnAnswer();
        string ticket = Launched();
        _fixture.Clock.UtcNow += TimeSpan.FromMinutes(10);
        _fixture.Live(OnBoard.Workstream.LastSessionId!, "busy", _fixture.Clock.UtcNow);
        Shell.Refresh();
        _fixture.Clock.UtcNow += TimeSpan.FromSeconds(30);
        Shell.Refresh();

        Closes(ticket);

        Assert.That(Waiting(), Is.EqualTo(Answer));
    }

    [Test]
    public void WhatCameForACardUnderWay_IsNotTakenInPlaceOfWhatItsStartCarries()
    {
        StartsWithAnAnswer();
        string ticket = Launched();
        _fixture.Stores.Tells.Write(new PendingStopRequest(OnBoard.Workstream.LastSessionId!, Card, Card, "Another.", _fixture.Clock.UtcNow, _fixture.Clock.UtcNow.AddDays(7)));
        Shell.StartCardCommand.Execute(OnBoard);

        Closes(ticket);

        Assert.That(Waiting(), Does.Contain(Answer).And.Contain("Another."));
    }

    [Test]
    public void ACardGivenAnotherSession_KeepsIt_WhenTheReplacementOfItsLastOneEnds()
    {
        const string adopted = "c1b2c3d4-0000-4000-8000-0000000000cc";
        StartsWithAnAnswer();
        string ticket = Launched();
        _sink.Reminted(ticket, new RemintedPayload(OnBoard.Workstream.LastSessionId!, Minted, "Resume exited 1."));
        Pump();
        new ResumePoint(_fixture.Plans).Remember(Card, adopted);
        Shell.Refresh();

        Closes(ticket);
        Shell.Refresh();

        Assert.That(OnBoard.Workstream.LastSessionId, Is.EqualTo(adopted));
    }

    private void Ends(RunOutcome outcome, int tokens, DateTimeOffset started) =>
        new HeadlessStarts((key, why) => Shell.StartLost(key, why), Shell.CarriedAnswers.Ended, work => work()).Ended(new RunRecord(Guid.NewGuid(), Card, null,
            Session, RunReason.Owner, started, started.AddSeconds(90), outcome, null, new RunTokens(Output: tokens)));

    private void StartsWithAnAnswer()
    {
        LeaveAnAnswer();
        Shell.Board.RememberSession(Card, Session);
        Shell.StartCardCommand.Execute(OnBoard);
    }

    private void WritesATranscript(string session)
    {
        string project = Directory.CreateDirectory(Path.Combine(_fixture.Folders.ClaudeProjects, "p")).FullName;
        File.WriteAllText(Path.Combine(project, $"{session}.jsonl"), "{}");
    }

    private void LeaveAnAnswer() =>
        _fixture.Stores.Tells.Write(new PendingStopRequest(Session, Card, Card, Answer, _fixture.Clock.UtcNow, _fixture.Clock.UtcNow.AddDays(7)));

    private void Closes(string ticket)
    {
        _sink.ShimConnected(ticket, 1);
        _sink.Started(ticket, new StartedPayload(Session, 2));
        _sink.Disconnected(ticket);
        Pump();
    }

    private string? Waiting() => _fixture.Stores.Tells.Waiting(OnBoard.Workstream.LastSessionId!)?.Text;

    /// <summary>The ticket of the last launch, expected by the sink as the launcher would have it.</summary>
    private string Launched()
    {
        string[] arguments = [.. _fixture.Processes.Started.Last().Arguments];
        string ticket = arguments[Array.IndexOf(arguments, "--ticket") + 1];
        _sink.Expect(ticket, Card, _fixture.Runs[^1].Id);

        return ticket;
    }

    private void Opens()
    {
        string session = OnBoard.Workstream.LastSessionId!;
        _fixture.Live(session, "busy", _fixture.Clock.UtcNow);
        Shell.Refresh();
        _fixture.Gone(session);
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
