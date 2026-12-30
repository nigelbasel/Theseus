using System.Text.Json.Nodes;
using Theseus.Model.Domain;
using Theseus.Model.Locks;
using Theseus.Model.Mcp;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.Mcp;

/// <summary>record_tests against what Theseus recorded: refused when it disagrees, and the session's word when nothing was recorded.</summary>
[TestFixture]
public class RecordedTestsClaimTests
{
    private const string Commit = "abc1234";
    private const string Base = "897f5be8";
    private const string Primary = "4f327093";
    private static readonly DateTimeOffset Nine = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    private string _folder = null!;
    private List<TestRun> _runs = null!;
    private CheckTools _tools = null!;
    private DateTimeOffset _now;

    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("theseus-recorded-claim-").FullName;
        _runs = [];
        _now = Nine;
        _tools = new CheckTools(key => ProjectCards.Card(key, "p", role: key == "review" ? WorkstreamRole.Reviewer : WorkstreamRole.Tester) with { ChecksFor = "builder" },
            _ => new CheckStepFacts("builder", "Build the login", "login", _folder, "nigel/theseus", string.Empty, Nine),
            folder => new StepCheckRecords(folder), () => _now) { RunsOf = _ => _runs };
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    private void Ran(string command, int? exit, string[] passed, string[]? failed = null, string commit = Commit, bool dirty = false, bool counted = true, string? scenario = null, string? replaces = null, string assembly = "shop.dll")
    {
        failed ??= [];
        _now = _now.AddMinutes(1);
        _runs.Add(new TestRun($"r{_runs.Count}", "tests", "suite", commit, dirty, command, command, _now)
        {
            Scenario = scenario,
            Replaces = replaces,
            ExitCode = exit,
            EndedUtc = exit is null ? null : _now,
            Suites = !counted ? null : [new SuiteResult(assembly, passed.Length + failed.Length, 0, failed.Length, failed, [.. passed.Concat(failed).Select(test => new TestName(test).Key)])],
        });
        _now = _now.AddMinutes(1);
    }

    private ProjectToolOutcome Report(int run, int failed, Action<JsonObject>? more = null)
    {
        JsonObject arguments = new() { ["commit"] = Commit, ["run"] = run, ["failed"] = failed };

        if (failed > 0)
        {
            arguments["base_commit"] = Base;
            arguments["primary_commit"] = Primary;
        }

        more?.Invoke(arguments);

        return _tools.Call(CheckTools.RecordTests, new McpSession("s", "tests", "tests"), arguments);
    }

    private void Reviewed() =>
        _tools.Call(CheckTools.RecordReview, new McpSession("s", "review", "review"), new JsonObject { ["commit"] = Commit });

    private TestsHalf Kept => new StepCheckRecords(_folder).Read().Current!.Tests!;

    private static JsonArray Verdict(string name, bool passed) => new(new JsonObject { ["name"] = name, ["passed"] = passed, ["reason"] = "seen" });

    [Test]
    public void FiguresThatAgree_AreKeptWithTheRecordedOnes()
    {
        Ran("suite", 0, ["A", "B"]);

        Assert.That(Report(2, 0).IsError, Is.False);
        Assert.That((Kept.Recorded!.Run, Kept.Recorded.Failed), Is.EqualTo(((int?)2, (int?)0)));
    }

    [TestCase(3, 1)]
    [TestCase(2, 0)]
    public void FiguresThatDisagree_AreRefused_WithTheRecordedOnes_AndNothingIsKept(int run, int failed)
    {
        Ran("suite", 1, ["A"], ["B"]);

        ProjectToolOutcome outcome = Report(run, failed);

        Assert.That(outcome.IsError, Is.True);
        Assert.That(outcome.Text, Does.Contain("2 run, 1 failed"));
        Assert.That(new StepCheckRecords(_folder).Read().Current, Is.Null);
    }

    [Test]
    public void AResultWithNoRecordedRun_IsKeptAsTheSessionsWord()
    {
        Assert.That(Report(2, 0).IsError, Is.False);
        Assert.That(Kept.Recorded, Is.Null);
        Assert.That(Kept.RecordedBesideReported, Is.EqualTo("The Tests card reported 2 run, 0 failed: the session's word. Theseus recorded no run of it."));
    }

    [Test]
    public void ARunOnAChangedTree_OrOnAnotherCommit_DoesNotCount()
    {
        Ran("suite", 1, [], ["A"], dirty: true);
        Ran("suite", 1, [], ["A"], commit: Base);

        Assert.That(Report(1, 0).IsError, Is.False);
        Assert.That(Kept.Recorded, Is.Null);
    }

    [Test]
    public void ARunWithNoResultFile_LeavesTheCountsTheSessionsWord_ButItsErrorIsNotPassedOver()
    {
        Ran("npm test", 1, [], counted: false);
        Assert.That(Report(9, 0).IsError, Is.True);

        Ran("npm test", 0, [], counted: false);
        Assert.That(Report(9, 0).IsError, Is.False);
        Assert.That(Kept.RecordedBesideReported, Does.Contain("the session's word").And.Contain("an earlier run of \"npm test\" ended as exit 1"));
    }

    [Test]
    public void ABuildThroughTheScript_LeavesTheTestsCounted_AndItsFailureIsNotPassedOver()
    {
        Ran("dotnet build Shop.sln", 0, [], counted: false);
        Ran("suite", 0, ["A", "B"]);

        Assert.That(Report(9, 0).IsError, Is.True);
        Assert.That(Report(2, 0).IsError, Is.False);
        Assert.That(Kept.RecordedBesideReported, Does.Not.Contain("dotnet build"));

        Ran("dotnet build Shop.sln", 1, [], counted: false);
        Assert.That(Report(2, 0).IsError, Is.True);
    }

    [Test]
    public void ABuildAlone_IsNoRecordOfTests()
    {
        Ran("dotnet build Shop.sln", 0, [], counted: false);

        Assert.That(Report(2, 0).IsError, Is.False);
        Assert.That(Kept.Recorded, Is.Null);
    }

    [TestCase("dotnet build Shop.sln -c Release", true)]
    [TestCase("docker compose -p shop build web", true)]
    [TestCase("npm run build", true)]
    [TestCase("docker build -t shop .", true)]
    [TestCase("docker buildx build .", true)]
    [TestCase("docker-compose build", true)]
    [TestCase("docker compose -f a.yml --profile web build web", true)]
    [TestCase("npm ci", true)]
    [TestCase("yarn build", true)]
    [TestCase("docker compose up --build --exit-code-from tests", false)]
    [TestCase("docker compose run --build tests", false)]
    [TestCase("docker compose -f build/docker-compose.yml run --rm tests", false)]
    [TestCase("docker compose -p build run tests", false)]
    [TestCase("docker run --rm -v ./build:/out image pytest", false)]
    [TestCase("docker build --target test .", false)]
    [TestCase("npm run build:test", false)]
    [TestCase("npm install-test", false)]
    [TestCase("yarn build-and-test", false)]
    [TestCase("dotnet build A.sln --target:VSTest", false)]
    [TestCase("dotnet build Shop.sln && dotnet test Shop.sln", false)]
    [TestCase("dotnet build Shop.sln -t:VSTest", false)]
    [TestCase("dotnet test Shop.build.Tests", false)]
    public void OnlyACommandThatIsABuildAlone_IsOne(string command, bool onlyBuilds)
    {
        Assert.That(new TestRun("r", "tests", "l", Commit, false, command, command, Nine).OnlyBuilds, Is.EqualTo(onlyBuilds));
    }

    [TestCase("docker compose up --build --exit-code-from tests")]
    [TestCase("dotnet build Shop.sln")]
    public void ARunWithCounts_IsNeverOnlyABuild(string command)
    {
        Ran(command, 0, ["A", "B"]);

        Assert.That(Report(9, 0).IsError, Is.True);
        Assert.That(Report(2, 0).IsError, Is.False);
        Assert.That(Kept.Recorded, Is.Not.Null);
    }

    [Test]
    public void AComposeTestRunWithNoCounts_IsNamed_AndItsTestsMayBeAdded()
    {
        Ran("docker compose run --build tests", 0, [], counted: false);
        Ran("suite", 0, ["A", "B"]);

        Assert.That(Report(9, 0).IsError, Is.False);
        Assert.That(Kept.RecordedBesideReported, Does.Contain("docker compose run --build tests"));
    }

    [Test]
    public void ASuiteSplitAcrossCommands_AddsUp_AndATestRunTwiceCountsOnce()
    {
        Ran("first half", 0, ["A", "B"]);
        Ran("second half", 1, ["C"], ["D"]);
        Ran("D again", 0, ["D"]);

        Assert.That(Report(4, 1).IsError, Is.False);
    }

    [Test]
    public void ARunCutOff_IsRefusedAsAPass_UntilALaterOneCoversItsTests()
    {
        Ran("crashed", 1, ["A", "B"]);
        Assert.That(Report(2, 0).IsError, Is.True);

        Ran("whole", 0, ["A", "B", "C"]);
        Assert.That(Report(3, 0).IsError, Is.False);
    }

    [Test]
    public void ATestOfTheSameName_InTwoFolders_CountsTwice()
    {
        Ran("npm test in ui", 0, ["App/renders"], assembly: @"C:\shop\ui");
        Ran("npm test in api", 0, ["App/renders"], assembly: @"C:\shop\api");

        Assert.That(Report(2, 0).IsError, Is.False);
    }

    [Test]
    public void ARunCutOffInOneFolder_IsNotCoveredByARunInAnother_WithTheSameNames()
    {
        Ran("npm test ui", 1, ["App/renders"], assembly: @"C:\shop\ui");
        Ran("npm test api", 0, ["App/renders"], assembly: @"C:\shop\api");

        Assert.That(Report(2, 0).IsError, Is.True);
    }

    [Test]
    public void AProjectThatDidNotBuild_IsNotMadeGoodByAnotherProjectsRun()
    {
        Ran("A", 1, [], counted: false);
        Ran("B", 0, ["B1"]);

        ProjectToolOutcome outcome = Report(1, 0);

        Assert.That(outcome.IsError, Is.True);
        Assert.That(outcome.Text, Does.Contain("--replaces r0"));

        Ran("A", 0, ["A1"]);

        Assert.That(Report(2, 0).IsError, Is.False);
    }

    [Test]
    public void AMistypedCommand_IsReplacedByTheRightOne_AndTheUserIsShownBoth()
    {
        Ran("typo", 1, [], counted: false);
        Ran("right", 0, ["A"], replaces: "r0");

        Assert.That(Report(1, 0).IsError, Is.False);
        Assert.That(Kept.RecordedBesideReported, Does.Contain("\"typo\" ended as exit 1").And.Contain("a later run stands in its place"));
    }

    [Test]
    public void ACommandWithNoResultFile_BesideOneWithCounts_IsNamed_AndItsTestsAreTheSessionsWord()
    {
        Ran("dotnet", 0, ["A", "B"]);
        Ran("npm test", 0, [], counted: false);

        Assert.That(Report(1, 0).Text, Does.Contain("no counts for \"npm test\" (exit 0)").And.Contain("--results"));
        Assert.That(Report(9, 0).IsError, Is.False);
        Assert.That(Kept.RecordedBesideReported, Is.EqualTo("Theseus recorded 2 run, 0 failed, and no counts for \"npm test\" (exit 0), on abc1234. "
            + "The Tests card reported 9 run, 0 failed: beyond the recorded count, the session's word."));
    }

    [Test]
    public void AScenarioRunWithFilesChanged_OrInPlaceOfAFaultyRun_SaysSo()
    {
        Ran("typo", 1, [], counted: false, scenario: "sign-in");
        Ran("right", 0, [], dirty: true, counted: false, scenario: "sign-in", replaces: "r0");

        Assert.That(Report(1, 0, arguments => arguments["scenarios"] = Verdict("sign-in", true)).IsError, Is.False);
        Assert.That(Kept.Scenarios.Single().Source, Is.EqualTo("recorded by Theseus, with files changed from the commit, after 1 faulty run was replaced"));
    }

    [Test]
    public void AnEarlierFailureOfTheSameCommand_IsNamed()
    {
        Ran("suite", 1, ["A"], ["B"]);
        Ran("suite", 0, ["A", "B"]);

        Assert.That(Report(2, 0).IsError, Is.False);
        Assert.That(Kept.RecordedBesideReported, Does.Contain("an earlier run of \"suite\" ended as 2 run, 1 failed, exit 1: B"));
    }

    [Test]
    public void ARunOfThePassBefore_DoesNotCount()
    {
        Ran("old", 1, [], ["A"]);
        Report(1, 1);
        Reviewed();
        Ran("new", 0, ["A"]);

        Assert.That(Report(1, 0).IsError, Is.False);
    }

    [Test]
    public void ATestSaidToFailOnTheBase_ThatWasRecordedPassingThere_IsRefused()
    {
        Ran("suite", 1, [], ["A"]);
        Ran("A on base", 0, ["A"], commit: Base);

        ProjectToolOutcome outcome = Report(1, 1, arguments => arguments["failing_on_base"] = new JsonArray(new JsonObject { ["test"] = "A", ["error"] = "x" }));

        Assert.That(outcome.IsError, Is.True);
        Assert.That(outcome.Text, Does.Contain("passed on the base commit"));
    }

    [Test]
    public void ATestSaidToBeFixedSince_ThatWasRecordedFailingThere_IsRefused()
    {
        Ran("suite", 1, [], ["A"]);
        Ran("A on primary", 1, [], ["A"], commit: Primary);

        ProjectToolOutcome outcome = Report(1, 1, arguments => arguments["fixed_since"] = new JsonArray(new JsonObject { ["what"] = "A", ["commit"] = "1111111" }));

        Assert.That(outcome.Text, Does.Contain("not fixed there"));
    }

    [Test]
    public void AScenarioWhoseRunFailed_CannotBeReportedAsPassed_NorLeftOut()
    {
        Ran("s", 1, [], counted: false, scenario: "sign-in");

        Assert.That(Report(1, 0, arguments => arguments["scenarios"] = Verdict("sign-in", true)).IsError, Is.True);
        Assert.That(Report(1, 0).IsError, Is.True);
        Assert.That(Report(1, 0, arguments => arguments["scenarios"] = Verdict("sign-in", false)).IsError, Is.False);
        Assert.That(Kept.Scenarios.Single().Source, Is.EqualTo("recorded by Theseus"));
    }

    [Test]
    public void AScenarioWhoseRunPassed_MayStillBeFailed_AndOneWithNoRunIsTheSessionsWord()
    {
        Ran("s", 0, [], counted: false, scenario: "sign-in");

        JsonArray verdicts = Verdict("Sign-in", false);
        verdicts.Add(new JsonObject { ["name"] = "look", ["passed"] = true, ["reason"] = "seen" });

        Assert.That(Report(1, 0, arguments => arguments["scenarios"] = verdicts).IsError, Is.False);
        Assert.That(Kept.Scenarios.Select(scenario => scenario.Source),
            Is.EqualTo(new[] { "the session's word: its recorded run passed", "the session's word" }));
    }

    [Test]
    public void AScenarioThatPassesOnThePrimaryNow_IsTakenFromThatRun()
    {
        Ran("s", 1, [], counted: false, scenario: "sign-in");
        Ran("s", 0, [], commit: Primary, counted: false, scenario: "sign-in");

        ProjectToolOutcome outcome = Report(1, 0, arguments =>
        {
            arguments["scenarios"] = Verdict("sign-in", true);
            arguments["primary_commit"] = Primary;
        });

        Assert.That(outcome.IsError, Is.False);
        Assert.That(Kept.Scenarios.Single().RecordedPassed, Is.True);
    }

    [Test]
    public void AScenarioOfTwoCommands_WithOneRunAgainOnThePrimary_KeepsTheOthersFailure()
    {
        Ran("a", 1, [], counted: false, scenario: "sign-in");
        Ran("b", 1, [], counted: false, scenario: "sign-in");
        Ran("a", 0, [], commit: Primary, counted: false, scenario: "sign-in");

        Assert.That(Report(1, 0, OnPrimary).IsError, Is.True);

        Ran("b", 0, [], commit: Primary, counted: false, scenario: "sign-in");

        Assert.That(Report(1, 0, OnPrimary).IsError, Is.False);
    }

    [Test]
    public void AReplacedRunOnTheTestedCommit_IsStillTold_WhenTheScenarioPassesOnThePrimary()
    {
        Ran("typo", 1, [], counted: false, scenario: "sign-in");
        Ran("right", 1, [], counted: false, scenario: "sign-in", replaces: "r0");
        Ran("right", 0, [], commit: Primary, counted: false, scenario: "sign-in");

        Assert.That(Report(1, 0, OnPrimary).IsError, Is.False);
        Assert.That(Kept.Scenarios.Single().Source, Does.Contain("1 faulty run was replaced"));
    }

    [Test]
    public void AWrongScenarioCommandRunTwice_IsReplacedWhole()
    {
        Ran("typo", 1, [], counted: false, scenario: "sign-in");
        Ran("typo", 1, [], counted: false, scenario: "sign-in");
        Ran("right", 0, [], counted: false, scenario: "sign-in", replaces: "r1");

        Assert.That(Report(1, 0, OnPrimary).IsError, Is.False);
        Assert.That(Kept.Scenarios.Single().Source, Does.Contain("1 faulty run was replaced"));
    }

    [Test]
    public void AReplacedFailure_DoesNotBringBackItsCommandsEarlierPass()
    {
        Ran("a", 0, [], counted: false, scenario: "sign-in");
        Ran("a", 1, [], counted: false, scenario: "sign-in");
        Ran("b", 1, [], counted: false, scenario: "sign-in", replaces: "r1");

        Assert.That(Report(1, 0, OnPrimary).IsError, Is.True);
    }

    [Test]
    public void AReplacementOnAnotherCommit_ReplacesNothing()
    {
        Ran("typo", 1, [], counted: false, scenario: "sign-in");
        Ran("right", 0, [], commit: Base, counted: false, scenario: "sign-in", replaces: "r0");

        Assert.That(Report(1, 0, OnPrimary).IsError, Is.True);
    }

    [Test]
    public void AScenarioRunAgainUntilItPassed_SaysHowOftenItFailed_AndNeverItsCommand()
    {
        Ran("hidden", 1, [], counted: false, scenario: "sign-in");
        Ran("hidden", null, [], counted: false, scenario: "sign-in");
        Ran("hidden", 0, [], counted: false, scenario: "sign-in");

        Assert.That(Report(1, 0, OnPrimary).IsError, Is.False);
        Assert.That(Kept.Scenarios.Single().Source, Is.EqualTo("recorded by Theseus, after 2 earlier runs failed"));
        Assert.That(new RecordedRuns(_runs).Scenarios.Single().Words, Is.EqualTo("passed, after 2 earlier runs failed"));
    }

    [Test]
    public void AScenarioThatFailedOnTheTestedCommit_AndPassesOnThePrimary_WasNotRunAgainUntilItPassed()
    {
        Ran("hidden", 1, [], counted: false, scenario: "sign-in");
        Ran("hidden", 0, [], commit: Primary, counted: false, scenario: "sign-in");

        Assert.That(Report(1, 0, OnPrimary).IsError, Is.False);
        Assert.That(Kept.Scenarios.Single().Source, Is.EqualTo("recorded by Theseus"));
    }

    [Test]
    public void AScenarioRunAgainUntilItPassed_StillSaysSo_OnceItPassesOnThePrimaryToo()
    {
        Ran("hidden", 1, [], counted: false, scenario: "sign-in");
        Ran("hidden", 0, [], counted: false, scenario: "sign-in");
        Ran("hidden", 0, [], commit: Primary, counted: false, scenario: "sign-in");

        Assert.That(Report(1, 0, OnPrimary).IsError, Is.False);
        Assert.That(Kept.Scenarios.Single().Source, Is.EqualTo("recorded by Theseus, after 1 earlier run failed"));
    }

    private static void OnPrimary(JsonObject arguments)
    {
        arguments["scenarios"] = Verdict("sign-in", true);
        arguments["primary_commit"] = Primary;
    }

    [Test]
    public void TheRecordedFigures_StandBesideTheReported_OnlyOnceTheReviewHasPassed()
    {
        Ran("suite", 0, ["A"]);
        Report(1, 0);
        Assert.That(new StepCheckRecords(_folder).Read().RecordedBesideReported, Is.Null);

        Reviewed();

        Assert.That(new StepCheckRecords(_folder).Read().RecordedBesideReported,
            Is.EqualTo("Theseus recorded 1 run, 0 failed on abc1234. The Tests card reported 1 run, 0 failed."));
    }
}
