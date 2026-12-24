using Theseus.App.Services;
using Theseus.Model.Domain;
using Theseus.Model.Launching;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Model.Projects.UseCases;
using Theseus.Model.Worktrees;
using Theseus.Tests.Projects;
using static Theseus.Tests.Projects.ClarityFixtures;

namespace Theseus.Tests.Checks;

/// <summary>A step that has landed or reported back is never shown as waiting on its review and tests.</summary>
[TestFixture]
public class FinishedStepsTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private string _folder = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("theseus-finished-steps-").FullName;
        Directory.CreateDirectory(Path.Combine(_folder, ".git"));
        File.WriteAllText(Path.Combine(_folder, ".git", "HEAD"), "ref: refs/heads/owner/login\n");
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    private CheckStepFacts Step => new("builder", "Login", "login", _folder, "owner/project", string.Empty, Nine) { Branch = "owner/login" };

    private FinishedSteps Steps(bool isMerged = false, LinkReport? report = null, DateTimeOffset? handedWork = null,
        DateTimeOffset? started = null, bool isLive = false, IReadOnlyList<Link>? links = null) =>
        new(new FakeGit(isMerged), key => new BoardSnapshotCard(ProjectCards.Card(key, "p", "login") with { WorkingDirectory = _folder }, string.Empty,
                SessionLifecycle.Idle, isLive, false, started, false),
            () => links ?? (report is null ? [] : [ProjectViewFixtures.NewLink(LinkKind.ReportsBack, "builder", "lead") with { LatestReport = report }]),
            _ => handedWork);

    private static LinkReport Report(string? verdict) => new(Nine, "session", "REPORT.md", "Done.", verdict);

    [Test]
    public void ACardLandedWithAnUnsettledPass_HasNoReviewAndTestsWait_AndItsChecksSayWhy()
    {
        using TestProjectsFolder projects = TestProjectsFolder.Create();
        ProjectFileReading reading = WriteBym(projects);
        List<PieceOfWork> pieces = [.. BymPieces(projects, live: false)];
        int index = pieces.FindIndex(piece => piece.Status.State == StageNodeState.Checking && piece.IsCurrentPiece && piece.Card is not null);
        StepCheckRecords records = new StepCheckRecords(_folder);
        records.Begin();

        IReadOnlyList<WaitKind> Waits()
        {
            pieces[index] = pieces[index] with { Checks = records.Read(), CheckCards = [] };

            return [.. ProjectOverview.For(reading.File!, pieces, [], [], 0).Waits.Select(wait => wait.Kind)];
        }

        Assert.That(Waits(), Has.Member(WaitKind.ChecksStalled), "the pass is open and nothing runs it");

        new StepCheckEnd(new NoCheckCards(), _ => records).CloseIfIdle(Step, Steps(isMerged: true).Of(Step)!, _ => false);

        Assert.Multiple(() =>
        {
            Assert.That(Waits(), Has.No.Member(WaitKind.ChecksStalled).And.No.Member(WaitKind.ChecksStuck));
            Assert.That(records.Read().Summary, Is.EqualTo("closed, since its work has landed in owner/project"));
        });
    }

    [Test]
    public void AStepWhoseWorkIsNeitherLandedNorReported_GoesOn() => Assert.That(Steps().Of(Step), Is.Null);

    [TestCase("done", true)]
    [TestCase(null, true)]
    [TestCase("partial", false)]
    public void AStep_IsOverOnceItReportsBackAsDone(string? verdict, bool isOver) =>
        Assert.That(Steps(report: Report(verdict)).Of(Step) is not null, Is.EqualTo(isOver));

    [Test]
    public void AStepGivenMoreWorkSinceItReported_GoesOn()
    {
        Assert.That(Steps(report: Report("done"), handedWork: Nine.AddHours(1)).Of(Step), Is.Null, "handed to its running session");
        Assert.That(Steps(report: Report("done"), started: Nine.AddHours(1)).Of(Step), Is.Null, "started with it");
    }

    [Test]
    public void AStepWhoseLatestReportWasRejected_GoesOn_ThoughAnEarlierOneStands()
    {
        Link earlier = ProjectViewFixtures.NewLink(LinkKind.ReportsBack, "builder", "lead") with { LatestReport = Report("done") };
        Link rejected = ProjectViewFixtures.NewLink(LinkKind.ReportsBack, "builder", "other") with
        {
            LatestReport = Report("done") with { AtUtc = Nine.AddHours(1) },
            Rejection = new LinkRejection(Nine.AddHours(2), "not this", null),
        };

        Assert.That(Steps(links: [earlier, rejected]).Of(Step), Is.Null);
    }

    [TestCase(true, true)]
    [TestCase(false, false)]
    public void ALandedStep_GoesOn_WhileItsSessionRunsWithNothingReported(bool isLive, bool goesOn) =>
        Assert.That(Steps(isMerged: true, isLive: isLive).Of(Step)!.GoesOn, Is.EqualTo(goesOn));

    [Test]
    public void AStalledOrStuckPass_OfAStepKnownToBeOver_IsNotAskedAbout()
    {
        using TestProjectsFolder projects = TestProjectsFolder.Create();
        PieceOfWork piece = BymPieces(projects, live: false).First(each => each.IsCurrentPiece && each.Card is not null && each.Status.State == StageNodeState.Checking);
        PieceOfWork stalled = piece with { Checks = new CheckHistory([], new PassInProgress(1)), CheckCards = [] };

        Assert.That(stalled.ChecksStalledBecause, Is.Not.Null);
        Assert.That((stalled with { Card = piece.Card! with { IsWorkOver = true } }).ChecksStalledBecause, Is.Null);

        CheckPass unsettled = new CheckPass(1, new ReviewHalf("r", "abc", [new CheckFinding("1.1", FindingKind.Naming, "Name it.")], [], string.Empty, Nine),
            new TestsHalf("t", "abc", 10, 0, string.Empty, [], Nine));
        PieceOfWork stuck = piece with { Card = piece.Card! with { IsPausedByChecks = true }, Checks = new CheckHistory([.. Enumerable.Range(1, CheckHistory.PassLimit).Select(pass => unsettled with { Pass = pass })]) };

        Assert.That(stuck.AsksAboutStuckChecks, Is.True);
        Assert.That((stuck with { Card = stuck.Card! with { IsWorkOver = true } }).AsksAboutStuckChecks, Is.False);
    }

    [Test]
    public void AStuckPass_HandedToTheLead_AsksTheOwnerNothing_UntilTheLeadAsksForHisDecision()
    {
        using TestProjectsFolder projects = TestProjectsFolder.Create();
        PieceOfWork piece = BymPieces(projects, live: false).First(each => each.IsCurrentPiece && each.Card is not null && each.Status.State == StageNodeState.Checking);
        CheckPass unsettled = new CheckPass(1, new ReviewHalf("r", "abc", [new CheckFinding("1.1", FindingKind.Naming, "Name it.")], [], string.Empty, Nine),
            new TestsHalf("t", "abc", 10, 0, string.Empty, [], Nine));
        CheckHistory withLead = new CheckHistory([.. Enumerable.Range(1, CheckHistory.PassLimit).Select(pass => unsettled with { Pass = pass })])
        {
            HandedToLeadAfter = CheckHistory.PassLimit,
        };
        PieceOfWork stuck = piece with { Card = piece.Card! with { IsPausedByChecks = true }, Checks = withLead };
        PieceOfWork asked = stuck with { Checks = withLead with { OwnerAskedBecause = "Only you can say whether it may keep its name." } };

        Assert.Multiple(() =>
        {
            Assert.That(stuck.AsksAboutStuckChecks, Is.False);
            Assert.That(stuck.WaitsOnLeadForChecks, Is.True);
            Assert.That(asked.AsksAboutStuckChecks, Is.True);
            Assert.That(asked.WaitsOnLeadForChecks, Is.False);
            Assert.That(new UnsettledChecks(asked.Checks, CommitsSince: 0).Text, Does.Contain("Only you can say whether it may keep its name"));
        });
    }

    private sealed class FakeGit(bool isMerged) : IGit
    {
        public GitResult Run(string workingDirectory, params string[] arguments) => arguments[0] == "reflog"
            ? new GitResult(0, "abc\trefs/heads/owner/login@{2026-12-18T08:00:00+00:00}\tcommit: The fix\n", string.Empty)
            : new GitResult(isMerged ? 0 : 1, string.Empty, string.Empty);
    }

    private sealed class NoCheckCards : ICheckCards
    {
        public string CardFor(CheckStepFacts step, WorkstreamRole role, IReadOnlyList<string> reach, string brief) => string.Empty;

        public bool IsRunning(string key) => false;

        public string? Start(string key, string brief) => null;

        public void Tell(string builder, string text, bool start)
        {
        }

        public bool TellLead(string builder, string text) => true;

        public string? LeadOf(string builder) => "lead";

        public void Pause(string builder, string reason)
        {
        }

        public void LiftPause(string builder)
        {
        }
    }
}
