using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Kanban;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;
using static Theseus.Tests.Projects.ProjectViewFixtures;

namespace Theseus.Tests.ViewModels;

/// <summary>A piece's lessons, or why it skipped them, are seen on its box and on its card of All projects.</summary>
[TestFixture]
public class LessonsSeenTests
{
    private readonly List<string> _shown = [];
    private TestProjectsFolder _folder = null!;
    private ProjectViews _views = null!;

    [SetUp]
    public void SetUp()
    {
        _shown.Clear();
        _folder = TestProjectsFolder.Create();
        _views = new ProjectViews(_folder);
    }

    [TearDown]
    public void TearDown() => _folder.Dispose();

    [Test]
    public void WrittenLessons_AreALinkOnTheBoxAndItsCard()
    {
        ProjectViewModel view = _views.One("feature", Files("lessons.md"));
        PieceNodeViewModel box = view.AllNodes.Single();

        Assert.That((box.HasLessons, box.Lessons!.Label, box.LessonsSkipped), Is.EqualTo((true, "✎ Lessons", string.Empty)));
        Assert.That(CardOf(view).Box.Lessons, Is.SameAs(box.Lessons));
    }

    [Test]
    public void SkippedLessons_SayWhy()
    {
        PieceNodeViewModel box = _views.One("feature", Skipped("nothing new was learnt")).AllNodes.Single();

        Assert.That((box.HasLessons, box.LessonsSkipped), Is.EqualTo((false, "Lessons skipped: nothing new was learnt")));
    }

    [Test]
    public void APieceWithNeither_SaysNothing()
    {
        PieceNodeViewModel box = _views.One("feature", Files("plan.md")).AllNodes.Single();

        Assert.That((box.HasLessons, box.LessonsSkipped), Is.EqualTo((false, string.Empty)));
    }

    [TestCase("feature", "Compound")]
    [TestCase("freeform", "lessons.md")]
    public void TheLink_OpensTheRecordsWindow_WithTheLessonsChosen(string pipeline, string row)
    {
        ProjectCommands actions = _views.Actions with
        {
            ShowRecords = (piece, stage) =>
            {
                RecordsViewModel records = new(piece, stage, _ => { });
                _shown.Add($"{stage}: {records.Selected!.FileName}: {records.Text.Trim()}");
            },
        };

        _views.One(pipeline, Files("aaa.md", "lessons.md"), actions: actions).AllNodes.Single().Lessons!.Command.Execute(null);

        Assert.That(_shown, Is.EqualTo(new[] { $"{row}: lessons.md: # lessons.md" }));
    }

    [Test]
    public void WithNoRecordsWindow_TheLinkOpensTheFile()
    {
        PieceNodeViewModel box = _views.One("feature", Files("lessons.md")).AllNodes.Single();

        box.Lessons!.Command.Execute(null);

        Assert.That(_views.Ran.Single(), Is.EqualTo($"Open:{box.Piece.Lessons!.File}"));
    }

    [Test]
    public void LessonsWrittenSinceTheLastRefresh_AppearOnTheBoxAndCardAlreadyShown()
    {
        ProjectViewModel before = _views.One("freeform", Files("notes.md"));
        PieceNodeViewModel box = before.AllNodes.Single();
        int drawn = box.Version;

        ProjectViewModel after = _views.One("freeform", Files("notes.md", "lessons.md"), previous: before);

        Assert.That(after.AllNodes.Single(), Is.SameAs(box));
        Assert.That((box.HasLessons, box.Version), Is.EqualTo((true, drawn + 1)));
    }

    [Test]
    public void AnOwingPieces_StateIsCountedOnItsOwnChip() =>
        Assert.That(StateCountViewModel.TextOf(StageNodeState.LessonsOwed, 2), Is.EqualTo("✎ 2 owing lessons"));

    [Test]
    public void ARound_WhoseOnlyWorkLeftIsLessons_IsNotShownAsDone()
    {
        ProjectFileReading reading = WriteOne(_folder, "feature", Files("plan.md"), objectiveDone: true);
        IReadOnlyList<PieceCard> cards = [Card(ACard)];
        IReadOnlyList<PieceOfWork> pieces = PiecesOfWork.Build(reading, _ => null, cards, [], asksForLessons: _ => true);

        ProjectViewModel view = ProjectViewModel.Build(reading, pieces, LinksOn([], cards), [], _views.Settings, _views.Actions);

        Assert.That(view.Rounds.Single().State, Is.EqualTo(StageNodeState.LessonsOwed));
    }

    private KanbanCardViewModel CardOf(ProjectViewModel view) =>
        KanbanViewModel.Build([new KanbanProjectSource(OneProject, "One", view)], _views.Settings, _ => null, _ => { }, (_, _) => { }).Cards.Single();

    private static Dictionary<string, string> Skipped(string reason) => new() { [SkippedStages.FileName] = $"Lessons: {reason}\n" };
}
