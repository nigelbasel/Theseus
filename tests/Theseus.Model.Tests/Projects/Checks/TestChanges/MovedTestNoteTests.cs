using System.Text.Json.Nodes;
using Theseus.Model.Domain;
using Theseus.Model.Mcp;
using Theseus.Model.Projects;

namespace Theseus.Tests.Projects.Checks;

/// <summary>A test Theseus reads as deleted, which was moved unchanged, is cleared by the builder's note saying where it is now, once the reviewer has checked it.</summary>
[TestFixture]
public class MovedTestNoteTests
{
    private const string NewFile = "tests/Totals/BasketTotalsTests.cs";
    private static readonly DateTimeOffset Nine = new(2026, 12, 29, 9, 0, 0, TimeSpan.Zero);
    private static readonly TestWeakening Deleted = new("BasketTests.TotalIsFive", "the test was deleted", "tests/BasketTests.cs");

    private string _folder = null!;
    private string _worktree = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("theseus-moved-").FullName;
        _worktree = Directory.CreateTempSubdirectory("theseus-moved-worktree-").FullName;
        Directory.CreateDirectory(Path.Combine(_worktree, "tests", "Totals"));
        File.WriteAllText(Path.Combine(_worktree, NewFile),
            "public class BasketTotalsTests\n{\n    [Test]\n    public void TotalIsFive() => Assert.That(new Basket(2, 3).Total, Is.EqualTo(5));\n}\n");

        StepCheckRecords records = new(_folder);
        records.Begin();
        records.Compared(new TestComparison([Deleted], [], []));
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_folder, recursive: true);
        Directory.Delete(_worktree, recursive: true);
    }

    [Test]
    public void AMovedTest_MisreadAsDeleted_IsClearedByANoteNamingWhereItIsNow()
    {
        ProjectToolOutcome outcome = Record(Note(NewFile, "BasketTotalsTests.TotalIsFive"));

        ReviewHalf review = new StepCheckRecords(_folder).Read().Current!.Review!;
        Assert.That(outcome.IsError, Is.False, outcome.Text);
        Assert.That(review.Findings, Is.Empty);
        Assert.That(review.AcceptedTestNotes.Single().MovedTo, Is.EqualTo($"{NewFile}, BasketTotalsTests.TotalIsFive"));
        Assert.That(review.Comments, Does.Contain($"moved unchanged to {NewFile}, BasketTotalsTests.TotalIsFive"));
    }

    [Test]
    public void ANoteNamingAFileThatIsNotThere_IsRefused_AndTheFindingStands()
    {
        ProjectToolOutcome outcome = Record(Note("tests/Totals/Missing.cs", "BasketTotalsTests.TotalIsFive"));

        Assert.That(outcome.IsError, Is.True);
        Assert.That(outcome.Text, Does.Contain("tests/Totals/Missing.cs"));
        Assert.That(new StepCheckRecords(_folder).Read().Current!.Review, Is.Null);
    }

    [Test]
    public void ANoteNamingATestTheFileDoesNotHave_IsRefused()
    {
        ProjectToolOutcome outcome = Record(Note(NewFile, "BasketTotalsTests.TotalIsSix"));

        Assert.That(outcome.IsError, Is.True);
        Assert.That(outcome.Text, Does.Contain("TotalIsSix"));
    }

    [Test]
    public void ANoteNamingTheTestWhereItWas_IsRefused()
    {
        ProjectToolOutcome outcome = Record(Note(Deleted.Path, Deleted.Test));

        Assert.That(outcome.IsError, Is.True);
        Assert.That(outcome.Text, Does.Contain("where it was"));
    }

    [Test]
    public void ANoteNamingAFileOutsideTheWorktree_IsRefused()
    {
        ProjectToolOutcome outcome = Record(Note("../elsewhere/BasketTotalsTests.cs", "BasketTotalsTests.TotalIsFive"));

        Assert.That(outcome.IsError, Is.True);
    }

    private static JsonObject Note(string file, string test) => new()
    {
        ["id"] = "1.T1",
        ["why"] = "I read both: it asserts the same total of five.",
        ["moved_to"] = file,
        ["test_now"] = test,
    };

    private ProjectToolOutcome Record(JsonObject note)
    {
        Workstream reviewer = new("review", "Review", "#208DD7", false, @"C:\work", [], "Review.", 0, "New", false, false, false, null, [], null, Nine)
        {
            Role = WorkstreamRole.Reviewer,
            ChecksFor = "builder",
        };
        CheckTools tools = new(_ => reviewer, _ => new CheckStepFacts("builder", "Build the basket", "basket", _folder, "main", string.Empty, Nine, _worktree),
            folder => new StepCheckRecords(folder), () => Nine)
        {
            ReadFile = path => File.Exists(path) ? File.ReadAllText(path) : null,
        };

        return tools.Call(CheckTools.RecordReview, new McpSession("session", "review", "Review"), new JsonObject
        {
            ["commit"] = "abc1234",
            ["findings"] = new JsonArray(),
            ["accepted_test_notes"] = new JsonArray(note),
            ["comments"] = "Read.",
        });
    }
}
