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
    private static readonly TestWeakening Deleted = new("BasketTests.TotalIsFive", TestWeakening.Deleted, "tests/BasketTests.cs");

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
    public void AStepKnownWithoutItsWorktree_ReadsTheMovedTestInTheBuildersCode()
    {
        ProjectToolOutcome outcome = Record(Note(NewFile, "BasketTotalsTests.TotalIsFive"), stepWorktree: string.Empty, codeOf: _worktree);

        Assert.That(outcome.IsError, Is.False, outcome.Text);
        Assert.That(new StepCheckRecords(_folder).Read().Current!.Review!.AcceptedTestNotes, Has.Count.EqualTo(1));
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

    [TestCase("./tests/BasketTests.cs", "TotalIsFive")]
    [TestCase("Tests\\BasketTests.cs", "basketTests.TotalIsFive")]
    public void ANoteNamingTheTestWhereItWas_IsRefused_HoweverItIsSpelled(string file, string test)
    {
        Directory.CreateDirectory(Path.Combine(_worktree, "tests"));
        File.WriteAllText(Path.Combine(_worktree, "tests", "BasketTests.cs"), "public void TotalIsFive() { }\n");

        Assert.That(Record(Note(file, test)).Text, Does.Contain("where it was"));
    }

    [Test]
    public void ANoteNamingATestWhoseNameOnlyStartsTheSame_IsRefused()
    {
        Assert.That(Record(Note(NewFile, "BasketTotalsTests.TotalIs")).IsError, Is.True);
    }

    [Test]
    public void ANoteThatATestWasMoved_CannotClearOneThatWasOnlyLoosened()
    {
        File.WriteAllText(Path.Combine(_worktree, NewFile), "public void TotalIsTen() { }\n");
        new StepCheckRecords(_folder).Compared(new TestComparison(
            [new TestWeakening("BasketTests.TotalIsTen", "an assertion was loosened from `Is.EqualTo(10)` to `Is.GreaterThan(0)`", "tests/BasketTests.cs")], [], []));

        ProjectToolOutcome outcome = Record(Note(NewFile, "BasketTotalsTests.TotalIsTen"));

        Assert.That(outcome.IsError, Is.True);
        Assert.That(outcome.Text, Does.Contain("not a test Theseus found deleted"));
    }

    [TestCase("Basket > totals five when two and three", false)]
    [TestCase("Basket > totals six when two and three", true)]
    public void AScriptTestsName_IsLookedForWhole(string test, bool isRefused)
    {
        File.WriteAllText(Path.Combine(_worktree, "tests", "Totals", "basket.test.ts"),
            "describe('Basket', () => {\n  it('totals five when two and three', () => expect(total(2, 3)).toBe(5));\n});\n");
        new StepCheckRecords(_folder).Compared(new TestComparison(
            [new TestWeakening("Basket > totals five when two and three", TestWeakening.Deleted, "tests/basket.test.ts")], [], []));

        Assert.That(Record(Note("tests/Totals/basket.test.ts", test)).IsError, Is.EqualTo(isRefused));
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

    private ProjectToolOutcome Record(JsonObject note) => Record(note, _worktree, null);

    private ProjectToolOutcome Record(JsonObject note, string stepWorktree, string? codeOf)
    {
        Workstream reviewer = new("review", "Review", "#208DD7", false, @"C:\work", [], "Review.", 0, "New", false, false, false, null, [], null, Nine)
        {
            Role = WorkstreamRole.Reviewer,
            ChecksFor = "builder",
        };
        CheckTools tools = new(_ => reviewer, _ => new CheckStepFacts("builder", "Build the basket", "basket", _folder, "main", string.Empty, Nine, stepWorktree),
            folder => new StepCheckRecords(folder), () => Nine)
        {
            ReadFile = path => File.Exists(path) ? File.ReadAllText(path) : null,
            CodeOf = _ => codeOf,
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
