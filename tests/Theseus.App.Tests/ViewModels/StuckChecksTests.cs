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
        + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n| step | step | owner/step | a-repo |\n";

    private static readonly DateTimeOffset Nine = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;
    private Queue<string?> _answers = null!;
    private List<string> _asked = null!;
    private List<string> _delivered = null!;
    private int? _commitsSince;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(Nine);
        _projects = TestProjectsFolder.Create();
        _answers = [];
        _asked = [];
        _delivered = [];
        _commitsSince = 0;
        _fixture.Card("step");
        _projects.Write($"{Project}/{ProjectFile.FileName}", TestProjectsFolder.ProjectText("A project", body: Objective));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
        FailFivePasses();

        Shell.AskText = (_, _, _) => _answers.Count > 0 ? _answers.Dequeue() : null;
        Shell.RunsChecksItself = true;
        Shell.CommitsSinceChecked = _ => _commitsSince;
        Shell.StuckChecks = new StuckChecks(key => Shell.CheckStepOf(Shell.Board.Card(key)!.Workstream), Shell.CheckRecords, Shell.CheckCards.LiftPause,
            _asked.Add, Deliver, Shell.StopUntilStarted, Shell, Shell.Say);
        Shell.Reconcile.Run();

        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.OpenAllProjectsCommand.CanExecute(null);
        }, TimeSpan.FromSeconds(10)), Is.True, "the project was never read");

        Shell.CheckCards.Pause("step", "Review and tests did not converge after 5 passes: Rename it.");
        Shell.OpenProject(Project);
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
    [TestCase(null, "Theseus cannot tell whether it has been fixed since")]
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
    public void RunAgain_WhileTheOwnerHoldsTheCardAnotherWay_IsOff_AndSaysWhy()
    {
        Step.Workstream = Step.Workstream with { IsBlocked = true };
        Shell.Board.Persist(Step);
        Shell.Refresh();

        WaitAnswerViewModel runAgain = Line!.Answers.Single(answer => answer.Label == "Run review and tests again");

        Assert.That(runAgain.Command.CanExecute(null), Is.False);
        Assert.That(runAgain.Then, Does.Contain("is marked blocked"));
    }

    [Test]
    public void AcceptAsItStands_ClosesTheChecksForTheReason_AndTellsTheStepToFinish()
    {
        _answers.Enqueue("The name is fine.");

        Press("Accept as it stands…");

        Assert.Multiple(() =>
        {
            Assert.That(Step.Workstream.IsPaused, Is.False);
            Assert.That(Checks.ClosedBecause, Is.EqualTo("the owner accepted it as it stands: The name is fine"));
            Assert.That(_delivered.Single(), Does.Contain("The name is fine.").And.Contain("report_back"));
            Assert.That(Line, Is.Null);
        });
    }

    [Test]
    public void SendBack_EndsThePause_AndGivesTheStepTheNote()
    {
        _answers.Enqueue("Use the name from the spec.");

        Press("Send back with a note…");

        Assert.Multiple(() =>
        {
            Assert.That(Step.Workstream.IsPaused, Is.False);
            Assert.That(_delivered.Single(), Does.Contain("Use the name from the spec."));
            Assert.That(Checks.HasGivenUp, Is.False);
            Assert.That(_asked, Is.Empty, "the step asks once it has committed");
            Assert.That(Line, Is.Null);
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
        Assert.That(_delivered, Is.Empty);
        Assert.That(Line, Is.Not.Null);
    }

    [Test]
    public void StopTheCard_StopsItUntilTheOwnerStartsIt_AndTheQuestionGoes()
    {
        Press("Stop the card");

        Assert.Multiple(() =>
        {
            Assert.That(_fixture.Settings.Settings.CardsStoppedByOwner, Is.EqualTo(new[] { "step" }));
            Assert.That(Step.Workstream.IsPaused, Is.False, "one thing holds it, not two");
            Assert.That(Step.StopReason?.Kind, Is.EqualTo(WhyStoppedKind.StoppedByYou));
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
    }

    [Test]
    public void WhileItIsPaused_TheLineStands_WhateverTheRecordsWereLetPast()
    {
        Shell.CheckRecords.Of(Path.Combine(_projects.Folder, Project, "work", "step")).LetRunOn();
        Shell.Refresh();

        Assert.That(Line, Is.Not.Null);
    }

    private void Press(string answer) => Line!.Answers.Single(each => each.Label == answer).Command.Execute(null);

    private string Deliver(string key, string text)
    {
        _delivered.Add(text);

        return $"{key} is started with it.";
    }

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
