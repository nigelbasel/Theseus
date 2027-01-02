using Theseus.Model.Projects;
using static Theseus.Tests.Projects.ProjectViewFixtures;

namespace Theseus.Tests.Projects;

/// <summary>What a piece of work says of its lessons: the file it wrote, or why it skipped them.</summary>
[TestFixture]
public class LessonsOfAPieceTests
{
    private TestProjectsFolder _folder = null!;

    [SetUp]
    public void SetUp() => _folder = TestProjectsFolder.Create();

    [TearDown]
    public void TearDown() => _folder.Dispose();

    [TestCase("feature")]
    [TestCase("bug")]
    [TestCase("freeform")]
    public void WrittenLessons_AreTheirFile(string pipeline)
    {
        PieceOfWork piece = OnePiece(_folder, pipeline, Files("lessons.md"));

        Assert.That(piece.Lessons!.File, Is.EqualTo(Path.Combine(piece.RecordsFolder!, "lessons.md")));
    }

    [Test]
    public void ABeforeKitPiecesLessons_AreStillSeen() =>
        Assert.That(OnePiece(_folder, "feature", Files("lessons.md"), beforeKit: true).Lessons?.File, Does.EndWith("lessons.md"));

    [Test]
    public void SkippedLessons_GiveTheirReason()
    {
        PieceOfWork piece = OnePiece(_folder, "feature", new Dictionary<string, string> { ["skipped.md"] = "Lessons: nothing new was learnt\n" });

        Assert.That((piece.Lessons!.File, piece.Lessons.SkippedBecause), Is.EqualTo(((string?)null, "nothing new was learnt")));
    }

    [Test]
    public void LessonsWrittenAfterASkip_AreWhatIsSeen()
    {
        Dictionary<string, string> records = Files("lessons.md");
        records["skipped.md"] = "Lessons: nothing new was learnt\n";

        PieceOfWork piece = OnePiece(_folder, "feature", records);

        Assert.That((piece.Lessons!.File is null, piece.Lessons.SkippedBecause), Is.EqualTo((false, (string?)null)));
    }

    [Test]
    public void APieceWithNeither_HasNoLessons() =>
        Assert.That(OnePiece(_folder, "feature", Files("plan.md")).Lessons, Is.Null);
}
