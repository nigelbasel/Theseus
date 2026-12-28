using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>A step paused since its review and tests did not settle: what the owner is told, and that each answer does what it says.</summary>
[TestFixture]
public class StuckChecksTests
{
    private const string Project = "a-project";

    private const string Objective =
        "## Phase 0: Start\n\n### Objective 0.1: Something\n- [ ] A criterion.\n\n**Pipeline:** feature\n"
        + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n| step | step | — | — |\n";

    private const string Session = "0e1a4b1f-6f35-4d3a-9d6a-0c9f5a1f7a11";

    private static readonly DateTimeOffset Nine = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;
    private Queue<string?> _answers = null!;
    private List<string> _asked = null!;
    private int? _commitsSince;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(Nine);
        _projects = TestProjectsFolder.Create();
        _answers = [];
        _asked = [];
        _commitsSince = 0;
        _fixture.Card("step", lastSessionId: Session);
        _fixture.InstallHook();
        _projects.Write($"{Project}/{ProjectFile.FileName}", TestProjectsFolder.ProjectText("A project", body: Objective));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
        FailFivePasses();

        Shell.PlanAsks = new PlanAsks(() => null, (_, _, _) => null) { Reason = _ => _answers.Count > 0 ? _answers.Dequeue() : null };
        Shell.RunsChecksItself = true;
        Shell.CommitsSinceChecked = _ => _commitsSince;
        Shell.StuckChecks = Shell.StuckChecksAsking(_asked.Add);
        Shell.Reconcile.Run();

        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.OpenAllProjectsCommand.CanExecute(null);
        }, TimeSpan.FromSeconds(10)), Is.True, "the project was never read");

        Shell.OpenProject(Project);
        PauseByItsChecks();
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    private ShellViewModel Shell => _fixture.Shell;

    private WorkstreamCardViewModel Step => Shell.Board.Card("step")!;

    private CheckHistory Checks => Shell.CheckRecords.Of(Path.Combine(_projects.Folder, Project, "work", "step")).Read();

    private WaitItemViewModel? Line => Shell.ProjectView!.Waits.SingleOrDefault(wait => wait.Item.Kind == WaitKind.ChecksStuck);

    [TestCase(0, "It has not been fixed since")]
    [TestCase(2, "2 commits have been made since")]
    [TestCase(null, "Theseus does not know yet whether it has been fixed since")]
    public void TheLine_SaysWhatWasLastFound_WhetherItIsFixedSince_AndOffersFourWaysOn(int? commitsSince, string since)
    {
        _commitsSince = commitsSince;
        Shell.Refresh();

        Assert.Multiple(() =>
        {
            Assert.That(Line!.Item.Text, Does.Contain("It is paused after 5 passes").And.Contain("Last found: Rename it 5.").And.Contain(since));
            Assert.That(Line.Answers.Select(answer => answer.Label),
                Is.EqualTo(new[] { "Run review and tests again", "Accept as it stands…", "Send back with a note…", "Stop the card" }));
        });
    }

    [Test]
    public void RunAgain_EndsThePause_AndAsksForAnotherPass()
    {
        Press("Run review and tests again");

        Assert.Multiple(() =>
        {
            Assert.That(Step.Workstream.IsPaused, Is.False);
            Assert.That(_asked, Is.EqualTo(new[] { "step" }));
            Assert.That(Checks.HasGivenUp, Is.False);
            Assert.That(Line, Is.Null);
        });
    }

    [Test]
    public void WhileTheStepIsBlocked_OnlyStopIsOffered_AndTheRestSayWhy()
    {
        Step.Workstream = Step.Workstream with { IsBlocked = true };
        Shell.Board.Persist(Step);
        Shell.Refresh();

        Assert.That(Line!.Answers.Where(answer => answer.Command.CanExecute(null)).Select(answer => answer.Label), Is.EqualTo(new[] { "Stop the card" }));
        Assert.That(Line.Answers.Take(3).Select(answer => answer.Then), Has.All.Contain("is marked blocked"));
    }

    [Test]
    public void AHoldPutOnAfterTheLineWasDrawn_LeavesThePause_AndSaysWhy()
    {
        StopTheProject();

        Shell.StuckChecks!.RunAgain("step");

        Assert.That(Step.Workstream.PausedBy, Is.EqualTo(BoardCheckCards.Pauser));
        Assert.That(_asked, Is.Empty);
        Assert.That(Shell.Notice, Does.Contain("Nothing was changed").And.Contain("is stopped"));
    }

    [Test]
    public void AcceptAsItStands_ClosesTheChecksForTheReason_AndStartsTheStepToFinish()
    {
        _answers.Enqueue("The name is fine.");

        Press("Accept as it stands…");

        Assert.Multiple(() =>
        {
            Assert.That(Step.Workstream.IsPaused, Is.False);
            Assert.That(Checks.ClosedBecause, Is.EqualTo("the owner accepted it as it stands: The name is fine"));
            Assert.That(_fixture.Runs, Has.Count.EqualTo(1), "its session is started");
            Assert.That(Line, Is.Null);
        });
    }

    [Test]
    public void SendBack_EndsThePause_AndStartsTheStepOnTheNote()
    {
        _answers.Enqueue("Use the name from the spec.");

        Press("Send back with a note…");

        Assert.Multiple(() =>
        {
            Assert.That(Step.Workstream.IsPaused, Is.False);
            Assert.That(_fixture.Runs, Has.Count.EqualTo(1), "its session is started");
            Assert.That(Checks.HasGivenUp, Is.False);
            Assert.That(_asked, Is.Empty, "the step asks once it has committed");
            Assert.That(Line, Is.Null);
        });
    }

    [Test]
    public void WhileItsSessionIsStillClosing_WordsWait_SinceItWouldNeverReadThem()
    {
        RunItsSession();
        PauseByItsChecks();
        Shell.Refresh();
        string[] waiting = ["Accept as it stands…", "Send back with a note…"];

        Assert.That(Line!.Answers.Where(answer => !answer.Command.CanExecute(null)).Select(answer => answer.Label), Is.EqualTo(waiting));
        Assert.That(Line.Answers.Where(answer => waiting.Contains(answer.Label)).Select(answer => answer.Then), Has.All.Contain("still handing over and closing"));

        _fixture.Gone(Session);
        Shell.Refresh();

        Assert.That(Line!.Answers.All(answer => answer.Command.CanExecute(null)), Is.True);
    }

    [Test]
    public void WithNoStopHook_WordsToARunningSession_AreOff_SinceNothingWouldHandThemOver()
    {
        RunItsSession();
        Step.Workstream = Step.Workstream.Pause(BoardCheckCards.Pauser, "It did not settle.");
        Shell.Board.Persist(Step);
        File.Delete(_fixture.Folders.HookSettings);

        Assert.That(Shell.StuckChecks!.HoldOfWords("step"), Does.Contain("stop hook is not installed"));
        Assert.That(Shell.StuckChecks.HoldOf("step"), Is.Null, "another pass needs no session");
    }

    [Test]
    public void SendBack_ToASessionThatIsNotClosing_TellsItTheNote()
    {
        RunItsSession();
        Step.Workstream = Step.Workstream.Pause(BoardCheckCards.Pauser, "It did not settle.");
        Shell.Board.Persist(Step);
        Shell.Refresh();
        _answers.Enqueue("Use the name from the spec.");

        Press("Send back with a note…");

        Assert.That(_fixture.Stores.Tells.Waiting(Session)?.Text, Does.Contain("Use the name from the spec."));
        Assert.That(_fixture.Runs, Is.Empty);
        Assert.That(Shell.Notice, Does.Contain("is sent back with your note.").And.Contain("could not be woken"), "a session that cannot be woken is said so");
    }

    [TestCase("Accept as it stands…")]
    [TestCase("Send back with a note…")]
    public void AStepThatCannotBeStarted_StaysPaused_AndTheQuestionStands(string answer)
    {
        DateTimeOffset? since = Step.Workstream.PausedUtc;
        StuckChecks stuck = new StuckChecks(Shell.Board.Card, Shell.CheckStepOf, Shell.CheckRecords, _ => null,
            (card, workstream) =>
            {
                card.Workstream = workstream;
                Shell.Board.Persist(card);
            }, _asked.Add, () => true, Shell.Deliver, (_, _) => "the terminal would not open", _ => { }, Shell, Shell.Say);

        if (answer.StartsWith("Accept", StringComparison.Ordinal))
        {
            stuck.Accept("step", "The name is fine.");
        }
        else
        {
            stuck.SendBack("step", "Use the name from the spec.");
        }

        Shell.Refresh();

        Assert.Multiple(() =>
        {
            Assert.That((Step.Workstream.PausedBy, Step.Workstream.PausedUtc), Is.EqualTo((BoardCheckCards.Pauser, since)));
            Assert.That((Checks.HasGivenUp, Checks.ClosedBecause), Is.EqualTo((true, (string?)null)));
            Assert.That(Shell.Notice, Does.Contain("nothing was changed: the terminal would not open"));
            Assert.That(Line, Is.Not.Null);
        });
    }

    [TestCase("Accept as it stands…", null)]
    [TestCase("Accept as it stands…", "  ")]
    [TestCase("Send back with a note…", null)]
    [TestCase("Send back with a note…", "  ")]
    public void WithoutWords_NothingChanges(string answer, string? words)
    {
        _answers.Enqueue(words);

        Press(answer);

        Assert.That(Step.Workstream.PausedBy, Is.EqualTo(BoardCheckCards.Pauser));
        Assert.That(_fixture.Runs, Is.Empty);
        Assert.That(Line, Is.Not.Null);
    }

    [Test]
    public void StopTheCard_LeavesItPausedByTheOwner_SoOnlyHeLetsItGoOn()
    {
        Press("Stop the card");

        Assert.Multiple(() =>
        {
            Assert.That((Step.Workstream.IsPaused, Step.Workstream.PausedBy), Is.EqualTo((true, (string?)null)));
            Assert.That(Line, Is.Null);
        });
    }

    [Test]
    public void ResumedAnyOtherWay_TheLineGoesWithThePause()
    {
        Step.Workstream = Step.Workstream.Resume();
        Shell.Board.Persist(Step);
        Shell.Refresh();

        Assert.That(Checks.HasGivenUp, Is.True, "the records still say five passes did not settle");
        Assert.That(Line, Is.Null);
        Assert.That(Shell.ProjectView!.AllNodes.Single(node => node.Piece.CardKey == "step").Piece.Status.WhoActs, Does.Contain("when it next runs: start it"));
    }

    [Test]
    public void WhileItIsPaused_TheLineStands_WhateverTheRecordsWereLetPast()
    {
        Shell.CheckRecords.Of(Path.Combine(_projects.Folder, Project, "work", "step")).LetRunOn();
        Shell.Refresh();

        Assert.That(Line, Is.Not.Null);
    }

    private void Press(string answer) => Line!.Answers.Single(each => each.Label == answer).Command.Execute(null);

    private void PauseByItsChecks() => Shell.CheckCards.Pause("step", "Review and tests did not settle after 5 passes: Rename it 5.");

    private void RunItsSession()
    {
        Step.Workstream = Step.Workstream.Resume();
        Shell.Board.Persist(Step);
        _fixture.Live(Session, "idle", Nine);
        Shell.Refresh();
    }

    private void StopTheProject() =>
        _fixture.Settings.Settings = _fixture.Settings.Settings with
        {
            ProjectRunStates = new Dictionary<string, IReadOnlyList<string>> { [Project] = [] },
        };

    private void FailFivePasses()
    {
        StepCheckRecords records = Shell.CheckRecords.Of(Path.Combine(_projects.Folder, Project, "work", "step"));

        for (int pass = 1; pass <= CheckHistory.PassLimit; pass++)
        {
            records.Begin();
            records.Review(new ReviewHalf("review", "abc1234", [new CheckFinding($"{pass}.1", FindingKind.Naming, $"Rename it {pass}.")], [], string.Empty, Nine));
            records.Tests(new TestsHalf("tests", "abc1234", 10, 0, string.Empty, [], Nine));
        }

        records.Told();
    }
}
