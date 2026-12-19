using System.Text.Json.Nodes;
using Theseus.Model.Domain;
using Theseus.Model.Mcp;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.Mcp;

/// <summary>record_review and record_tests: each is the Review or Tests card's own, and the pass is written once both are in.</summary>
[TestFixture]
public class CheckToolsTests
{
    private string _folder = null!;
    private CheckTools _tools = null!;
    private List<string> _finished = null!;
    private bool _hasLanded;

    private static readonly Dictionary<string, Workstream> Cards = new(StringComparer.OrdinalIgnoreCase)
    {
        ["builder"] = ProjectCards.Card("builder", "p", "login"),
        ["review"] = ProjectCards.Card("review", "p", role: WorkstreamRole.Reviewer) with { ChecksFor = "builder" },
        ["tests"] = ProjectCards.Card("tests", "p", role: WorkstreamRole.Tester) with { ChecksFor = "builder" },
    };

    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("theseus-check-tools-").FullName;
        _finished = [];
        _hasLanded = false;
        _tools = new CheckTools(key => Cards.GetValueOrDefault(key),
            key => key == "builder" ? new CheckStepFacts("builder", "Build the login", "login", _folder, "nigel/theseus", string.Empty, DateTimeOffset.UnixEpoch) : null,
            folder => new StepCheckRecords(folder), () => DateTimeOffset.UnixEpoch) { HasLanded = _ => _hasLanded };
        _tools.PassFinished += _finished.Add;
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    private ProjectToolOutcome Call(string tool, string card, JsonObject arguments) => _tools.Call(tool, new McpSession("s", card, card), arguments);

    private static JsonObject AReview => new()
    {
        ["commit"] = "abc1234",
        ["findings"] = new JsonArray(
            new JsonObject { ["kind"] = "PartialClass", ["text"] = "ShellViewModel.Checks.cs splits the shell to shorten it." },
            new JsonObject { ["kind"] = "no such kind", ["text"] = "Something else." }),
        ["comments"] = "Mostly clear.\nSee the findings.",
    };

    private static JsonObject ATestRun => new()
    {
        ["commit"] = "abc1234",
        ["run"] = 4612,
        ["failed"] = 0,
        ["scenarios"] = new JsonArray(new JsonObject { ["name"] = "login", ["passed"] = true, ["reason"] = "signs in\nand more" }),
    };

    [Test]
    public void BothHalvesRecorded_WriteOnePass_AndTellTheBuildersCard()
    {
        Assert.That(Call(CheckTools.RecordReview, "review", AReview).Text, Does.StartWith("Recorded your half of pass 1"));
        Assert.That(_finished, Is.Empty);

        ProjectToolOutcome outcome = Call(CheckTools.RecordTests, "tests", ATestRun);

        Assert.That(outcome.Text, Does.StartWith("Recorded. Pass 1 is complete"));
        Assert.That(_finished, Is.EqualTo(new[] { "builder" }));

        CheckPass pass = new StepCheckRecords(_folder).Read().Passes.Single();
        Assert.That(pass.Review.Findings.Select(finding => (finding.Id, finding.Kind)),
            Is.EqualTo(new[] { ("1.1", FindingKind.PartialClass), ("1.2", FindingKind.Other) }));
        Assert.That(pass.Review.Comments, Is.EqualTo("Mostly clear.\nSee the findings."));
        Assert.That(pass.Tests.Scenarios.Single(), Is.EqualTo(new ScenarioVerdict("login", true, "signs in")));
    }

    [TestCase("builder")]
    [TestCase("tests")]
    public void OnlyTheReviewCard_RecordsAReview(string card)
    {
        Assert.That(Call(CheckTools.RecordReview, card, AReview).IsError, Is.True);
    }

    private static JsonObject AFailingRun(params string[] failingOnBase) => new()
    {
        ["commit"] = "abc1234",
        ["run"] = 4612,
        ["failed"] = 1,
        ["base_commit"] = "897f5be8",
        ["primary_commit"] = "4f327093",
        ["failing_on_base"] = new JsonArray([.. failingOnBase.Select(test => new JsonObject { ["test"] = test, ["error"] = "Edge drew nothing.\nAt line 3" })]),
    };

    [Test]
    public void AFailingTest_ThatFailsOnTheBaseCommitToo_IsRecordedAsThePrimarys_AndThePassIsClean()
    {
        Call(CheckTools.RecordReview, "review", new JsonObject { ["commit"] = "abc1234" });
        Call(CheckTools.RecordTests, "tests", AFailingRun("DocsDiagramsTests"));

        CheckPass pass = new StepCheckRecords(_folder).Read().Passes.Single();

        Assert.Multiple(() =>
        {
            Assert.That(pass.IsClean, Is.True);
            Assert.That(pass.Tests.Failed, Is.Zero);
            Assert.That(pass.Tests.BaseCommit, Is.EqualTo("897f5be8"));
            Assert.That(pass.Tests.FailingOnBase.Single(), Is.EqualTo(new BaseFailure("DocsDiagramsTests", "Edge drew nothing.")));
        });
    }

    [Test]
    public void WhatIsFixedSinceOnThePrimary_IsRecordedWithItsCommit_AndDoesNotCount()
    {
        _hasLanded = true;
        JsonObject review = new()
        {
            ["commit"] = "abc1234",
            ["findings"] = new JsonArray(),
            ["primary_commit"] = "4f327093",
            ["fixed_since"] = Fixed("NextTurnTells shortens an expiry."),
        };
        JsonObject run = AFailingRun();
        run["fixed_since"] = Fixed("CorruptThenSaveTests.TheLockResourceTable_IsNotSavedOver");

        Call(CheckTools.RecordReview, "review", review);
        Call(CheckTools.RecordTests, "tests", run);

        CheckPass pass = new StepCheckRecords(_folder).Read().Passes.Single();
        Assert.Multiple(() =>
        {
            Assert.That((pass.IsClean, pass.Tests.Failed, pass.Review.PrimaryCommit, pass.Tests.PrimaryCommit), Is.EqualTo((true, 0, "4f327093", "4f327093")));
            Assert.That(pass.Review.FixedSince.Single(), Is.EqualTo(new FixedSince("NextTurnTells shortens an expiry.", "a9d3c6eb")));
            Assert.That(pass.Tests.FixedSince.Single(), Is.EqualTo(new FixedSince("CorruptThenSaveTests.TheLockResourceTable_IsNotSavedOver", "a9d3c6eb")));
        });
    }

    [TestCase(true, true)]
    [TestCase(false, false)]
    public void AFindingInLandedWork_NotCheckedOnThePrimaryAsItStands_IsRefused(bool hasLanded, bool isRefused)
    {
        _hasLanded = hasLanded;

        ProjectToolOutcome outcome = Call(CheckTools.RecordReview, "review", AReview);

        Assert.That(outcome.IsError, Is.EqualTo(isRefused), outcome.Text);
        Assert.That(outcome.Text.Contains("origin/nigel/theseus as it now stands", StringComparison.Ordinal), Is.EqualTo(isRefused));
    }

    [TestCase(false, TestName = "AFailureInLandedWork_NotCheckedOnThePrimaryAsItStands_IsRefused")]
    [TestCase(true, TestName = "AFailureOnTheBase_NotCheckedOnThePrimaryAsItStands_IsRefused")]
    public void AFailureNotCheckedOnThePrimary(bool failsOnTheBase)
    {
        _hasLanded = !failsOnTheBase;
        JsonObject run = failsOnTheBase ? AFailingRun("DocsDiagramsTests") : AFailingRun();
        run.Remove("primary_commit");

        Assert.That(Call(CheckTools.RecordTests, "tests", run).Text, Does.Contain("primary_commit"));
        Assert.That(new StepCheckRecords(_folder).Read().HasAny, Is.False);
    }

    [TestCase("DocsDiagramsTests", "not in both")]
    [TestCase("AnotherTest", "failed counts every failing test")]
    public void AFailingTest_IsFixedSinceOrStillFailing_AndCountedOnce(string fixedTest, string why)
    {
        JsonObject run = AFailingRun("DocsDiagramsTests");
        run["fixed_since"] = Fixed(fixedTest);

        Assert.That(Call(CheckTools.RecordTests, "tests", run).Text, Does.Contain(why));
    }

    [TestCase("login", 1, "", "recorded as passed", TestName = "AScenarioFixedSince_IsRecordedAsPassed_NotInFixedSince")]
    [TestCase("a scenario left out", 1, "B fails.", "Leave the tests in those two out of failures", TestName = "AFailureThatCounts_IsNotHiddenByWhatIsFixedSince")]
    public void WhatIsFixedSince_NeverHidesAFailure(string fixedSince, int failed, string failures, string why)
    {
        JsonObject run = AFailingRun();
        run["failed"] = failed;
        run["failures"] = failures;
        run["scenarios"] = new JsonArray(new JsonObject { ["name"] = "login", ["passed"] = true, ["reason"] = "signs in" });
        run["fixed_since"] = Fixed(fixedSince);

        Assert.That(Call(CheckTools.RecordTests, "tests", run).Text, Does.Contain(why));
        Assert.That(new StepCheckRecords(_folder).Read().HasAny, Is.False);
    }

    [Test]
    public void APrimaryThatCannotBeRun_IsSaid_AndNothingCountsAsChecked()
    {
        _hasLanded = true;
        Call(CheckTools.RecordReview, "review", new JsonObject { ["commit"] = "abc1234" });
        JsonObject run = AFailingRun("DocsDiagramsTests");
        run["failed"] = 2;
        run["failures"] = "LoginTests.SignsIn fails.";
        run.Remove("primary_commit");
        run["primary_not_run"] = "it does not build";

        Call(CheckTools.RecordTests, "tests", run);

        TestsHalf tests = new StepCheckRecords(_folder).Read().Passes.Single().Tests;
        Assert.That((tests.Failed, tests.IsRechecked), Is.EqualTo((1, false)));
        Assert.That(tests.Failures, Does.Contain("Not run on the primary as it now stands: it does not build"));
    }

    [Test]
    public void APrimaryRunAndNotRun_IsRefused()
    {
        JsonObject run = AFailingRun("DocsDiagramsTests");
        run["primary_not_run"] = "it does not build";

        Assert.That(Call(CheckTools.RecordTests, "tests", run).Text, Does.Contain("not both"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void OnlyWhatWasRecordedOnceLanded_CountsAsChecked(bool hasLanded)
    {
        _hasLanded = hasLanded;
        Call(CheckTools.RecordReview, "review", new JsonObject { ["commit"] = "abc1234" });

        Call(CheckTools.RecordTests, "tests", AFailingRun());

        Assert.That(new StepCheckRecords(_folder).Read().Passes.Single().Tests.IsRechecked, Is.EqualTo(hasLanded));
    }

    private static JsonArray Fixed(string what) => new(new JsonObject { ["what"] = what, ["commit"] = "a9d3c6eb" });

    [Test]
    public void AFailingTest_ThatPassesOnTheBaseCommit_CountsAgainstTheStep()
    {
        Call(CheckTools.RecordReview, "review", new JsonObject { ["commit"] = "abc1234" });
        Call(CheckTools.RecordTests, "tests", AFailingRun());

        CheckPass pass = new StepCheckRecords(_folder).Read().Passes.Single();

        Assert.That((pass.IsClean, pass.Tests.Failed), Is.EqualTo((false, 1)));
    }

    [TestCase(null, "Run each failing test on the step's base commit first")]
    [TestCase("abc1234ffff", "it has the step's change")]
    public void AFailingRun_NotRunOnTheBaseCommit_IsRefused_AndNothingIsRecorded(string? baseCommit, string why)
    {
        JsonObject run = AFailingRun();
        run["base_commit"] = baseCommit;

        Assert.That(Call(CheckTools.RecordTests, "tests", run).Text, Does.Contain(why));
        Assert.That(new StepCheckRecords(_folder).Read().HasAny, Is.False);
    }

    [Test]
    public void AFailingRun_WhoseBaseCommitCannotBeRun_SaysWhy_AndCountsAgainstTheStep()
    {
        JsonObject run = AFailingRun();
        run.Remove("base_commit");
        run["base_not_run"] = "It does not build.";

        Assert.That(Call(CheckTools.RecordTests, "tests", run).IsError, Is.False);
        Assert.That(new StepCheckRecords(_folder).Read().Current?.Tests?.Failed, Is.EqualTo(1));
        Assert.That(new StepCheckRecords(_folder).Read().Current?.Tests?.Failures, Does.EndWith("Not run on the base commit: It does not build."));
    }

    [Test]
    public void ATestExcusedByTheBase_NeedsTheBaseCommit_EvenWhenItCouldNotBeRun()
    {
        JsonObject run = AFailingRun("DocsDiagramsTests");
        run.Remove("base_commit");
        run["base_not_run"] = "It does not build.";

        Assert.That(Call(CheckTools.RecordTests, "tests", run).Text, Does.Contain("give base_commit"));
    }

    [TestCase("DrawsTests.Draws", "DrawsTests.Draws")]
    [TestCase("DrawsTests.Draws", "")]
    public void TestsExcusedByTheBase_AreEachNamedOnce(string first, string second)
    {
        JsonObject run = AFailingRun(first, second);
        run["failed"] = 2;

        Assert.That(Call(CheckTools.RecordTests, "tests", run).Text, Does.Contain("by its full name"));
    }

    [Test]
    public void APassRecordedBeforeBaseRuns_ReadsWithNoneFailingOnTheBase()
    {
        File.WriteAllText(Path.Combine(_folder, StepCheckRecords.PassesFile),
            "{\"Pass\":1,\"Review\":{\"Card\":\"r\",\"Commit\":\"abc\",\"Findings\":[],\"Fixed\":[],\"Comments\":\"\",\"AtUtc\":\"2026-12-04T09:00:00+00:00\"},"
            + "\"Tests\":{\"Card\":\"t\",\"Commit\":\"abc\",\"Run\":410,\"Failed\":0,\"Failures\":\"\",\"Scenarios\":[],\"AtUtc\":\"2026-12-04T09:00:00+00:00\"}}\n");

        Assert.That(new StepCheckRecords(_folder).Read().Passes.Single().Tests.FailingOnBase, Is.Empty);
    }

    [Test]
    public void AHalfThatArrivesAfterTheChecksWereClosed_IsNotRecorded_AndOpensNoPass()
    {
        new StepCheckRecords(_folder).Close("it has reported back");

        Assert.That(Call(CheckTools.RecordTests, "tests", ATestRun).Text, Does.Contain("closed, since it has reported back"));
        Assert.That(new StepCheckRecords(_folder).Read().IsUnderway, Is.False);
    }

    [Test]
    public void AHalfWithNoCommit_IsRefused()
    {
        JsonObject review = AReview;
        review.Remove("commit");

        Assert.That(Call(CheckTools.RecordReview, "review", review).Text, Does.Contain("git rev-parse HEAD"));
    }
}
