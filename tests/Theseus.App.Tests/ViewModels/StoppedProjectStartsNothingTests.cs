using Theseus.App.ViewModels;
using Theseus.Model.Duties;
using Theseus.Model.Links;
using Theseus.Model.Proposals;
using Theseus.Model.Projects;
using Theseus.Model.Settings;
using Theseus.Model.Stopping;
using Theseus.Tests.Projects;
using static Theseus.Tests.Projects.ProjectViewFixtures;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// While a project is stopped or stopping no card of it starts, by any route, and a card whose session runs on is asked
/// to stop and listed on its project with why. Built over the real shell, temporary folders and fakes.
/// </summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class StoppedProjectStartsNothingTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);
    private const string SessionA = "a1b2c3d4-0000-4000-8000-0000000000aa";
    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;

    private ShellViewModel Shell => _fixture.Shell;

    private AnsweredAtOnce Control => new(Shell.WorkstreamControl);

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    [Test]
    public void TheOwnersOwnStart_OfACardOfAStoppedProject_StartsIt_AndIsNotListedAsLeftRunning()
    {
        Build();
        Stopped();

        Shell.StartCardCommand.Execute(Shell.Board.Card(ACard));
        _fixture.Live(_fixture.Runs.Single().ClaudeSessionId, "busy", Nine.AddMinutes(1));
        Settle();

        Assert.Multiple(() =>
        {
            Assert.That(_fixture.Runs.Select(run => run.WorkstreamKey), Is.EqualTo(new[] { ACard }));
            Assert.That(Shell.Board.ProjectCards.Single(card => card.Name == OneProject).Unstopped, Is.Empty);
        });
    }

    [Test]
    public void TheOwnersStart_HeldForInputs_ThenStartWithoutInputs_StartsIt()
    {
        Build();
        _fixture.Card("other");
        LinkBook links = new(new LinkStateStore(Path.Combine(_fixture.Folders.Data, "links.json")), _fixture.Clock);
        ChainsViewModel chains = new(links, () => [.. Shell.Board.Cards], () => "briefs", Shell.Refresh, _ => { });
        Shell.Chains = chains;
        links.Add(LinkKind.HandsOver, "other", ACard, output: "HANDOFF.md");
        Stopped();
        chains.Update();

        Shell.StartCardCommand.Execute(Shell.Board.Card(ACard));
        int startedAtOnce = _fixture.Runs.Count;
        Shell.StartWithoutInputsCommand.Execute(null);

        Assert.That((startedAtOnce, _fixture.Runs.Select(run => run.WorkstreamKey).ToList()), Is.EqualTo((0, new List<string> { ACard })),
            "held for its inputs first, then started when the owner said to go without them");
    }

    [Test]
    public void AStartStillMakingItsWorktrees_WhenTheProjectStops_DoesNotLaunch()
    {
        Build();
        WorkstreamProposal proposal = Proposed();
        TaskCompletionSource made = new();
        Shell.WorktreeStarts.OffThread = (_, prepare) => made.Task.ContinueWith(_ => prepare(), TaskScheduler.Default);
        Approved(proposal);
        bool making = Shell.WorktreeStarts.IsMaking("follow-on");

        Stopped();
        made.SetResult();
        SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.Notice.Contains("is stopped", StringComparison.Ordinal) || _fixture.Processes.Started.Count > 0;
        }, TimeSpan.FromSeconds(10));
        _fixture.Dispatcher.RunAll();

        Assert.Multiple(() =>
        {
            Assert.That((making, _fixture.Processes.Started.Count), Is.EqualTo((true, 0)));
            Assert.That(Shell.Notice, Does.Contain("is stopped"));
        });
    }

    [Test]
    public void ADuty_OnACardOfAStoppedProject_StartsNothing()
    {
        Build();
        DutyBook book = new(new DutyStore(Path.Combine(_fixture.Folders.Data, "duties.json")), _fixture.Clock, TimeZoneInfo.Utc);
        book.Set(ACard, "Check in", "Say how it went.", DutyCadence.Every(TimeSpan.FromMinutes(5)), DutyEnd.Never, null);
        Shell.Duties = book;
        Stopped();
        _fixture.Clock.UtcNow = Nine.AddMinutes(6);

        Shell.TickDuties();

        Assert.That(_fixture.Processes.Started, Is.Empty);
    }

    [Test]
    public void ASessionsStart_OfACardOfAProjectStillStopping_StartsNothing()
    {
        Build();
        _fixture.Settings.Settings = _fixture.Settings.Settings with
        {
            ProjectRunStates = new Dictionary<string, IReadOnlyList<string>> { [OneProject] = ["another"] },
        };

        string? said = Control.Start(ACard, "Carry on.", ACard);

        Assert.Multiple(() =>
        {
            Assert.That(_fixture.Processes.Started, Is.Empty);
            Assert.That(said, Does.Contain("is stopped"));
        });
    }

    [Test]
    public void ASessionsStart_OfALiveCardOfAProjectStillStopping_HandsItNoWork()
    {
        Build(SessionA);
        _fixture.InstallHook();
        _fixture.Live(SessionA, "waiting", Nine.AddMinutes(-5));
        Settle();
        _fixture.Settings.Settings = _fixture.Settings.Settings with
        {
            ProjectRunStates = new Dictionary<string, IReadOnlyList<string>> { [OneProject] = [ACard] },
        };

        string? said = Control.Start(ACard, "Do something else.", "another");

        Assert.That(said, Does.Contain("is stopped"));
    }

    [Test]
    public void LetItRun_StartsTheCardsItsStopRecorded()
    {
        Build();
        _fixture.Settings.Settings = ProjectStops.Stop(_fixture.Settings.Settings, OneProject, new ProjectStopping(Nine)) with
        {
            ProjectRunStates = new Dictionary<string, IReadOnlyList<string>> { [OneProject] = [ACard] },
        };
        Settle();

        Shell.StartCardCommand.Execute(Shell.Board.Card(ACard));

        Assert.That(_fixture.Runs.Select(run => run.WorkstreamKey), Is.EqualTo(new[] { ACard }));
    }

    [Test]
    public void ACardStillOpeningWhenTheProjectStops_IsAskedOnceItsSessionRegisters()
    {
        Build();
        _fixture.InstallHook();
        Shell.StartCardCommand.Execute(Shell.Board.Card(ACard));
        string session = _fixture.Runs.Single().ClaudeSessionId;
        Shell.Board.Card(ACard)!.Lifecycle = Theseus.Model.Domain.SessionLifecycle.Launching;
        Shell.ConfirmProjectClose = (_, _, _) => true;
        Shell.Board.ProjectCards.Single(card => card.Name == OneProject).StopCommand!.Execute(null);
        bool askedWhileOpening = _fixture.Stores.StopRequests.Waiting(session) is not null;

        _fixture.Live(session, "busy", Nine.AddMinutes(1));
        Settle();
        Settle();

        Assert.That(askedWhileOpening, Is.False, "nothing to ask yet");

        Assert.That(_fixture.Stores.StopRequests.Waiting(session)?.WorkstreamKey, Is.EqualTo(ACard));
    }

    [TestCase(-60, true, TestName = "AResumingCard_HandedAStopInItsEarlierRun_IsAskedOnceItRegisters_EvenWhileThatStopCannotBeCleared")]
    [TestCase(2, false, TestName = "ACardHandedAStopInThisRun_IsNotAskedAgain")]
    public void AStopAlreadyHanded(int handedMinutesAfterNine, bool isAsked)
    {
        Build();
        _fixture.InstallHook();
        Shell.StartCardCommand.Execute(Shell.Board.Card(ACard));
        string session = _fixture.Runs.Single().ClaudeSessionId;
        Shell.Board.Card(ACard)!.Lifecycle = Theseus.Model.Domain.SessionLifecycle.Launching;
        Shell.ConfirmProjectClose = (_, _, _) => true;
        Shell.Board.ProjectCards.Single(card => card.Name == OneProject).StopCommand!.Execute(null);
        DateTimeOffset handed = Nine.AddMinutes(handedMinutesAfterNine);
        _fixture.Stores.StopRequests.Write(new PendingStopRequest(session, ACard, ACard, "Stop.", handed, Nine.AddHours(12)));
        _fixture.Stores.StopRequests.Claim(session, handed);

        // Held open, so the refresh that would clear a request from an earlier run cannot.
        using FileStream held = new(StopRequestPath.For(_fixture.Folders.StopRequests, session, StopRequestPath.DeliveredFolder)!,
            FileMode.Open, FileAccess.Read, FileShare.Read);
        _fixture.Live(session, "busy", Nine.AddMinutes(1));
        Settle();
        Settle();

        Assert.That(_fixture.Stores.StopRequests.Waiting(session) is not null, Is.EqualTo(isAsked));
    }

    [Test]
    public void AStoppedProject_ListsTheCardNotYetStopped_WithWhy_AndStopNow()
    {
        Build(SessionA);
        _fixture.InstallHook();
        _fixture.Live(SessionA, "busy", Nine.AddMinutes(-5));
        Settle();
        StopTheProject();

        Settle();

        ProjectCardViewModel project = Shell.Board.ProjectCards.Single(card => card.Name == OneProject);
        Assert.Multiple(() =>
        {
            Assert.That(project.Unstopped.Select(card => (card.Title, card.Why)),
                Is.EqualTo(new[] { (Shell.Board.Card(ACard)!.Title, "Working: it stops when its turn ends.") }));
            Assert.That(project.Unstopped.Single().StopNowCommand.CanExecute(null), Is.True);
        });
    }

    [Test]
    public void TheStoppedProjectsView_ListsTheCardNotYetStopped()
    {
        Build(SessionA);
        _fixture.InstallHook();
        _fixture.Live(SessionA, "busy", Nine.AddMinutes(-5));
        Settle();
        StopTheProject();
        Settle();

        Shell.OpenProject(OneProject);
        SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.ProjectView?.HasUnstopped == true;
        }, TimeSpan.FromSeconds(10));

        Assert.That(Shell.ProjectView?.Unstopped.Select(card => card.Key), Is.EqualTo(new[] { ACard }));
    }

    [TestCase("busy")]
    [TestCase("waiting")]
    public void StopTheProject_LeavesNothingRunning_AndStartTheProject_StartsExactlyThoseAgain(string status)
    {
        Build(SessionA);
        _fixture.InstallHook();
        _fixture.Live(SessionA, status, Nine.AddMinutes(-5));
        WorkstreamProposal proposal = Proposed();
        DutyBook book = new(new DutyStore(Path.Combine(_fixture.Folders.Data, "duties.json")), _fixture.Clock, TimeZoneInfo.Utc);
        book.Set(ACard, "Check in", "Say how it went.", DutyCadence.Every(TimeSpan.FromMinutes(5)), DutyEnd.Never, null);
        Shell.Duties = book;
        Settle();

        StopTheProject();
        Approved(proposal);
        _fixture.Clock.UtcNow = Nine.AddMinutes(6);
        Shell.TickDuties();
        bool asked = _fixture.Stores.StopRequests.Waiting(SessionA) is not null;
        _fixture.Gone(SessionA);
        Settle();
        int startedWhileStopped = _fixture.Processes.Started.Count;

        Shell.Board.ProjectCards.Single(card => card.Name == OneProject).StartCommand!.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That((asked, startedWhileStopped), Is.EqualTo((true, 0)), "the stop asked the card, and nothing started while it stood");
            Assert.That(_fixture.Runs.Select(run => run.WorkstreamKey), Is.EquivalentTo(new[] { ACard, "follow-on" }));
        });
    }

    [Test]
    public void ACardASessionMakesDuringTheStop_ToStartNow_DoesNotStart_AndJoinsTheStop()
    {
        Build();
        WorkstreamProposal proposal = Proposed();
        Stopped();

        ProposalApproval made = Shell.ApproveFromSession(proposal, startNow: true).GetAwaiter().GetResult();

        Assert.Multiple(() =>
        {
            Assert.That(made.Key, Is.EqualTo("follow-on"), made.Refusal);
            Assert.That(_fixture.Processes.Started, Is.Empty);
            Assert.That(_fixture.Settings.Settings.ProjectRunStates[OneProject], Does.Contain("follow-on"), "Let it run starts it");
            Assert.That(Shell.Notice, Does.EndWith("is stopped, so it starts when the project does."));
            Assert.That(_fixture.Stores.OwnerEvents.All().Select(told => told.Text), Has.Some.Contains("did not start after all").And.Some.Contains("so it starts when the project does"));
        });
    }

    private WorkstreamProposal Proposed()
    {
        LinkBook links = new(new LinkStateStore(Path.Combine(_fixture.Folders.Data, "links.json")), _fixture.Clock);
        ChainsViewModel chains = new(links, () => [.. Shell.Board.Cards], () => "briefs", Shell.Refresh, _ => { });
        Shell.Chains = chains;
        ProposalBook proposals = new(new ProposalStateStore(Path.Combine(_fixture.Folders.Data, "proposals.json")), _fixture.Clock);
        chains.Proposals = new ProposalsViewModel(proposals, () => [.. Shell.Board.Cards], Shell.ReviewProposal);
        string brief = Path.Combine(_fixture.Folders.Data, "BRIEF.md");
        File.WriteAllText(brief, "Do the thing.");
        WorkstreamProposal proposal = proposals.Propose(ACard, "a-session",
            new ProposalRequest("Follow on", brief, false, null, "Done.", [], null) { Objective = "0.1", Slug = "follow-on-piece" },
            new ProposalCheckResult(null, [])).Proposal!;

        return proposal;
    }

    private void Approved(WorkstreamProposal proposal)
    {
        ProposalApproval made = default!;
        Shell.Reconcile.Run();
        SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();
            made = Shell.ApproveFromSession(proposal, startNow: true).GetAwaiter().GetResult();

            return made.Key is not null;
        }, TimeSpan.FromSeconds(10));
        Assert.That(made.Key, Is.Not.Null, made.Refusal);
    }

    private void StopTheProject()
    {
        Shell.ConfirmProjectClose = (_, _, _) => true;
        Shell.Board.ProjectCards.Single(card => card.Name == OneProject).StopCommand!.Execute(null);
        Settle();
    }

    private void Build(string? lastSessionId = null)
    {
        _fixture = new ShellFixture(Nine);
        _projects = TestProjectsFolder.Create();
        _fixture.Card(ACard, lastSessionId);
        WriteOne(_projects, "feature", Files("research.md", "spec.md"));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
        Shell.Reconcile.Run();

        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.Board.Card(ACard)?.Workstream.Project == OneProject;
        }, TimeSpan.FromSeconds(10)), Is.True, "the card was never placed in the project");
    }

    private void Stopped()
    {
        _fixture.Settings.Settings = ProjectStops.Stop(_fixture.Settings.Settings, OneProject, new ProjectStopping(Nine));
        Settle();
    }

    private void Settle()
    {
        Shell.Refresh();
        SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.Board.ProjectCards.Any(card => card.Name == OneProject);
        }, TimeSpan.FromSeconds(10));
        Shell.Refresh();
        _fixture.Dispatcher.RunAll();
    }
}
