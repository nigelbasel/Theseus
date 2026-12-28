using System.Text.Json.Nodes;
using Theseus.Model.Domain;
using Theseus.Model.Mcp;
using Theseus.Model.Projects;
using Theseus.Model.Projects.UseCases;

namespace Theseus.Tests.Projects.Checks;

/// <summary>A review compares the change with the spec the owner accepted, and records what nobody asked for.</summary>
[TestFixture]
public class ReviewScopeTests
{
    private const string Accepted = "# Login\n\nRefuse a blank name.\n";
    private static readonly DateTimeOffset Nine = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    private string _folder = null!;

    [SetUp]
    public void SetUp() => _folder = Directory.CreateTempSubdirectory("theseus-scope-").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void TheReviewer_IsGivenTheAcceptedText_ThoughTheFileHasChanged()
    {
        SpecAcceptanceStore store = Store();
        store.AcceptIfConfirmed(Spec(Accepted), _ => true, Nine);

        string brief = Started(store.Texts!.ForReview(store.Latest("shop", "login"), "# Login\n\nAllow a blank name.\n"));

        string file = Path.Combine(_folder, StepCheckRecords.AcceptedSpecFile);
        Assert.That(File.ReadAllText(file), Is.EqualTo(Accepted));
        Assert.That(brief, Does.Contain($"version {SpecIdentity.Hash(Accepted)[..7]}").And.Contain(file));
    }

    [Test]
    public void ManyWeakenedTests_AreInAFile_WhichTheBriefNames()
    {
        TestComparison many = new([.. Enumerable.Range(0, 2_000).Select(test => new TestWeakening($"T.Number{test}", "the test was deleted", "a.cs"))], [], []);

        string brief = Started(SpecForReview.None, many);

        string file = Path.Combine(_folder, StepCheckRecords.ComparedTestsFile);
        Assert.That(brief, Does.Contain(file).And.Not.Contain("T.Number"));
        Assert.That(File.ReadAllText(file), Does.Contain("- 1.T2000: a.cs, T.Number1999: the test was deleted"));
    }

    [Test]
    public void ALongSpec_DoesNotLengthenTheBrief_WhichStartsTheReviewerOnACommandLine()
    {
        int apart = Started(new SpecForReview("1234567", new string('a', 80_000))).Length - Started(new SpecForReview("1234567", "Short.")).Length;

        Assert.That(apart, Is.Zero);
    }

    [Test]
    public void ASpecAcceptedBeforeItsTextWasKept_IsReadFromItsFile_WhileThatIsUnchanged()
    {
        SpecAcceptanceStore store = Store();
        store.Accept(Spec(Accepted).Accept(Nine));

        Assert.That(store.Texts!.ForReview(store.Latest("shop", "login"), Accepted).Text, Is.EqualTo(Accepted));
        Assert.That(Brief(store.Texts.ForReview(store.Latest("shop", "login"), "Changed.")), Does.Contain("is not available"));
    }

    [Test]
    public void AStepWithNoAcceptedSpec_IsComparedWithItsBrief()
    {
        Assert.That(Brief(Store().Texts!.ForReview(null, Accepted)), Does.Contain("compare the change with its brief"));
    }

    [TestCase("UnaskedRefactor", FindingKind.UnaskedRefactor)]
    [TestCase("DisabledTest", FindingKind.DisabledTest)]
    [TestCase("UnaskedFeature", FindingKind.UnaskedFeature)]
    [TestCase("DuplicatedCode", FindingKind.DuplicatedCode)]
    public void AScopeFinding_IsAskedFor_AndRecordedAsItsOwnKind(string named, FindingKind kind)
    {
        ProjectToolOutcome outcome = Record(new JsonObject { ["kind"] = named, ["text"] = "Login.cs: not in the spec." });

        Assert.That(Brief(SpecForReview.None), Does.Contain($"(kind {named})"));
        Assert.That(outcome.IsError, Is.False, outcome.Text);
        Assert.That(new StepCheckRecords(_folder).Read().Current!.Review!.Findings.Single().Kind, Is.EqualTo(kind));
    }

    [Test]
    public void AReviewer_CannotRecordAWeakenedTestItself()
    {
        ProjectToolOutcome outcome = Record(new JsonObject { ["kind"] = "TestWeakened", ["text"] = "One." });

        Assert.That((outcome.IsError, outcome.Text), Is.EqualTo((true, "Only Theseus records a weakened test, from its own comparison. Those it found are findings already; for another, use the kind DisabledTest or Tests.")));
    }

    [Test]
    public void AcceptingANote_NeedsAnIdOfThisPass_AndAReason()
    {
        StepCheckRecords records = new(_folder);
        records.Begin();
        records.Compared(new TestComparison([new TestWeakening("T.One", "the test was deleted", "a.cs")], [], []));

        Assert.That(Record(null, new JsonObject { ["id"] = "1.T9", ["why"] = "x" }).Text, Does.Contain("1.T9"));
        Assert.That(Record(null, new JsonObject { ["id"] = "1.T1" }).IsError, Is.True);
        Assert.That(Record(null, new JsonObject { ["id"] = "1.T1", ["why"] = "It asserted the old price." }).IsError, Is.False);
        Assert.That(new StepCheckRecords(_folder).Read().Current!.Review!.Findings, Is.Empty);
    }

    [Test]
    public void TheReviewersList_HasTheWeakenedTests_AndWhatWasNotCompared()
    {
        ComparedTests compared = new([new CheckFinding("1.T1", FindingKind.TestWeakened, "a.cs, T.One: the test was deleted")],
            ["a.cs, T.Two: `5` became `6`"], ["b.py: Theseus reads tests in C#, JavaScript and TypeScript only"], []);
        string list = new ComparedTestsForReview(compared, "main").Text;

        Assert.That(list, Does.Contain("- 1.T1: a.cs, T.One: the test was deleted").And.Contain("`5` became `6`").And.Contain("- b.py: "));
        Assert.That(list, Does.Not.Contain("put the test back"));
        Assert.That(new ComparedTestsForReview(compared with { IsCarriedOver = true }, "main").Text,
            Does.Contain("origin/main checks as much as it did before, put the id above in fixed_since"));
    }

    private string Brief(SpecForReview spec) => (new ReviewBrief("Build the login", _folder, "main", 1, [], "Rules.") { Spec = spec }).Text;

    private string Started(SpecForReview spec, TestComparison? tests = null)
    {
        FakeCheckCards cards = new();
        new StepCheckRecords(_folder).Clear();
        new StepCheckStart(cards, folder => new StepCheckRecords(folder), "Rules.")
            .Run(new CheckStepFacts("builder", "Build the login", "login", _folder, "main", string.Empty, Nine) { Spec = spec, TestChanges = tests });

        return cards.Started[0].Brief;
    }

    private ProjectToolOutcome Record(JsonObject? finding, JsonObject? note = null)
    {
        Workstream reviewer = new("review", "Review", "#208DD7", false, @"C:\work", [], "Review.", 0, "New", false, false, false, null, [], null, Nine)
        {
            Role = WorkstreamRole.Reviewer,
            ChecksFor = "builder",
        };
        CheckTools tools = new(_ => reviewer, _ => new CheckStepFacts("builder", "Build the login", "login", _folder, "main", string.Empty, Nine),
            folder => new StepCheckRecords(folder), () => Nine);

        return tools.Call(CheckTools.RecordReview, new McpSession("session", "review", "Review"), new JsonObject
        {
            ["commit"] = "abc1234",
            ["findings"] = finding is null ? new JsonArray() : new JsonArray(finding),
            ["accepted_test_notes"] = note is null ? new JsonArray() : new JsonArray(note),
            ["comments"] = "Read.",
        });
    }

    private SpecAcceptanceStore Store() => new(Path.Combine(_folder, "acceptances.json")) { Texts = new AcceptedSpecTexts(Path.Combine(_folder, "texts.json")) };

    private static SpecAtGate Spec(string text) => new("shop", "login", SpecIdentity.Hash(text), text, new WorkstreamSource(null));
}
