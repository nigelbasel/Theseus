using Theseus.Model.Domain;
using Theseus.Model.Kanban;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using static Theseus.Tests.Projects.ProjectViewFixtures;

namespace Theseus.Tests.Projects;

/// <summary>A piece whose work is over shows Lessons owed until it has written its lessons or said why it skipped them.</summary>
[TestFixture]
public class LessonsOwedTests
{
    private const string Lead = "a-lead";
    private static readonly string[] AllButLessons =
        ["research.md", "spec.md", "plan.md", "implementation.md", "evidence.md", "review.md"];

    private TestProjectsFolder _folder = null!;

    [SetUp]
    public void SetUp() => _folder = TestProjectsFolder.Create();

    [TearDown]
    public void TearDown() => _folder.Dispose();

    [Test]
    public void AnAcceptedFeature_WithNoLessons_OwesThem()
    {
        PieceStatus status = Accepted("feature", ["plan.md"]).Status;

        Assert.Multiple(() =>
        {
            Assert.That(status.State, Is.EqualTo(StageNodeState.LessonsOwed));
            Assert.That($"{status.Mark} {status.Text}",
                Is.EqualTo("✎ Lessons owed: lessons.md is not written, and nothing says why it was skipped."));
            Assert.That(status.WaitsForYou, Is.False);
        });
    }

    [Test]
    public void AnAcceptedBug_WithNoLessons_OwesThem() =>
        Assert.That(Accepted("bug", ["reproduction.md", "fix.md"]).Status.State, Is.EqualTo(StageNodeState.LessonsOwed));

    [Test]
    public void AnAcceptedPiece_WhoseRecordsAreKeptElsewhere_OwesItsLessons() =>
        Assert.That(Accepted("feature", []).Status.State, Is.EqualTo(StageNodeState.LessonsOwed));

    [Test]
    public void APieceUnderADoneObjective_WithNoLessons_OwesThem() =>
        Assert.That(Piece("feature", ["plan.md"], objectiveDone: true).Status.State, Is.EqualTo(StageNodeState.LessonsOwed));

    [Test]
    public void APieceWithOnlyItsLessonsLeft_OwesThem() =>
        Assert.That(Piece("feature", AllButLessons, specAccepted: true).Status.State, Is.EqualTo(StageNodeState.LessonsOwed));

    [Test]
    public void APieceWithMoreThanItsLessonsLeft_NamesItsNextStage() =>
        Assert.That(Piece("feature", ["research.md", "spec.md", "plan.md"], specAccepted: true).Status.Text, Is.EqualTo("Next: Implement."));

    [TestCase("lessons.md")]
    [TestCase("lessons-2.md")]
    public void WritingTheLessons_MakesItDone(string file) =>
        Assert.That(Accepted("feature", ["plan.md", file]).Status.State, Is.EqualTo(StageNodeState.Done));

    [Test]
    public void TellingTheseusTheLessonsWereSkipped_MakesItDone()
    {
        StageReports said = new(_ => null, (_, _) => new Dictionary<PipelineStage, string> { [PipelineStage.Compound] = "no rule was needed" });

        Assert.That(Accepted("bug", ["fix.md"], said).Status.State, Is.EqualTo(StageNodeState.Done));
    }

    [Test]
    public void ALineInTheSkippedFile_MakesItDone()
    {
        PieceOfWork piece = Accepted("feature", ["plan.md"], skipped: "Lessons: nothing new was learnt\n");

        Assert.That(piece.Status.State, Is.EqualTo(StageNodeState.Done));
    }

    [Test]
    public void AnUnacceptedPiece_WithEverythingButItsSkippedLessonsWritten_IsDone()
    {
        PieceOfWork piece = Piece("feature", AllButLessons, specAccepted: true, skipped: "Lessons: nothing new was learnt\n");

        Assert.Multiple(() =>
        {
            Assert.That(piece.Status.State, Is.EqualTo(StageNodeState.Done));
            Assert.That(piece.Stages[^1].State, Is.EqualTo(StageNodeState.NotNeeded));
            Assert.That(piece.Stages[^1].Reason, Is.EqualTo("nothing new was learnt"));
        });
    }

    [Test]
    public void FreeformWork_OwesNothing() =>
        Assert.That(Piece("freeform", ["notes.md"], objectiveDone: true).Status.State, Is.EqualTo(StageNodeState.Done));

    [Test]
    public void WorkFromBeforeTheKit_OwesNothing() =>
        Assert.That(Piece("feature", ["plan.md"], objectiveDone: true, beforeKit: true).Status.State, Is.EqualTo(StageNodeState.Done));

    [Test]
    public void ACardNoProjectFileLists_OwesNothing()
    {
        PieceOfWork unlisted = PiecesOfWork.Build(WriteBuildYourMarket(_folder), _ => null, BuildYourMarketBoard(), BuildYourMarketLinks(),
            asksForLessons: _ => true).First(piece => !piece.IsListed);

        Assert.That((unlisted.OwesLessons, unlisted.Status.State), Is.EqualTo((false, StageNodeState.NotInProject)));
    }

    [Test]
    public void APieceLessonsAreNotAskedOf_IsDone() =>
        Assert.That(Accepted("feature", ["plan.md"], asked: false).Status.State, Is.EqualTo(StageNodeState.Done));

    [Test]
    public void ASessionStillAtWork_OnAnAcceptedPiece_IsBusy() =>
        Assert.That(Accepted("feature", ["plan.md"], card: Card(ACard, SessionLifecycle.Running)).Status.State, Is.EqualTo(StageNodeState.Busy));

    [Test]
    public void WithItsSessionOpen_ItsButtonIsFocus()
    {
        PieceStatus status = Accepted("feature", ["plan.md"], card: Card(ACard, SessionLifecycle.Idle)).Status;

        Assert.That((status.Action, status.WhoActs), Is.EqualTo((PieceAction.Focus, "a-card; nothing for you unless it asks.")));
    }

    [Test]
    public void WithNoSession_ItsButtonIsStart()
    {
        PieceStatus status = Accepted("feature", ["plan.md"]).Status;

        Assert.That((status.Action, status.WhoActs), Is.EqualTo((PieceAction.Start, "a-card, once you start it.")));
    }

    [Test]
    public void ItSitsInTheLessonsColumn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(KanbanPlacement.ColumnOf(Accepted("feature", ["plan.md"])), Is.EqualTo(KanbanColumn.Lessons));
            Assert.That(KanbanPlacement.ColumnOf(Accepted("feature", [])), Is.EqualTo(KanbanColumn.Lessons));
        });
    }

    [TestCase(1, "1 owing its lessons")]
    [TestCase(2, "2 owing their lessons")]
    public void TheProjectsSentence_CountsItApart(int owing, string words)
    {
        PieceOfWork done = Accepted("feature", ["lessons.md"]);
        PieceOfWork owes = Piece("feature", ["plan.md"], objectiveDone: true) with { Lessons = null };

        string sentence = ProjectSummary.For([done, .. Enumerable.Repeat(owes, owing)]).Sentence;

        Assert.That(sentence, Does.Contain($": 1 done, {words}."));
    }

    [Test]
    public void StartProject_WithNoLead_ChoosesWorkStillToBuild_OverAPieceOwingItsLessons()
    {
        PieceOfWork owes = Accepted("feature", ["plan.md"]);
        PieceOfWork toBuild = Piece("feature", []) with { Card = Card("b-card"), CardKey = "b-card" };

        ProjectStart start = ProjectStart.For("One", [owes, toBuild]);

        Assert.That(start.Entries.Single().Key, Is.EqualTo("b-card"));
    }

    private PieceOfWork Accepted(string pipeline, string[] files, StageReports? said = null, string? skipped = null, PieceCard? card = null,
        bool asked = true) =>
        Build(pipeline, files, said, skipped, card, asked, reportAccepted: true);

    private PieceOfWork Piece(string pipeline, string[] files, bool specAccepted = false, bool objectiveDone = false, bool beforeKit = false,
        string? skipped = null) =>
        Build(pipeline, files, null, skipped, null, true, reportAccepted: false, specAccepted, objectiveDone, beforeKit);

    private PieceOfWork Build(string pipeline, string[] files, StageReports? said, string? skipped, PieceCard? card, bool asked,
        bool reportAccepted, bool specAccepted = false, bool objectiveDone = false, bool beforeKit = false)
    {
        using TestProjectsFolder own = TestProjectsFolder.Create();
        Dictionary<string, string> records = Files(files);

        if (skipped is not null)
        {
            records[SkippedStages.FileName] = skipped;
        }

        ProjectFileReading reading = WriteOne(own, pipeline, records, beforeKit, objectiveDone);

        if (reportAccepted)
        {
            string file = Path.Combine(own.Folder, OneProject, "project.md");
            string row = $"| {ACard} | {APiece} |";
            own.Write($"{OneProject}/project.md", File.ReadAllText(file).Replace(row, $"| {Lead} | lead-piece | owner/lead | a-repo |\n{row}", StringComparison.Ordinal));
            reading = Read(own, OneProject);
        }

        SpecAcceptance? acceptance = specAccepted
            ? new SpecAcceptance(OneProject, APiece, reading.Artefacts[APiece].SpecHash!, DateTimeOffset.UnixEpoch)
            : null;
        Link[] links = reportAccepted
            ?
            [
                NewLink(LinkKind.HandsOver, Lead, ACard),
                NewLink(LinkKind.ReportsBack, ACard, Lead) with { Output = "report.md", SatisfiedUtc = DateTimeOffset.UnixEpoch },
            ]
            : [];

        return PiecesOfWork.Build(reading, _ => acceptance, [card ?? Card(ACard), Card(Lead)], links, reports: said, asksForLessons: _ => asked)
            .Single(piece => piece.Name == APiece);
    }
}
