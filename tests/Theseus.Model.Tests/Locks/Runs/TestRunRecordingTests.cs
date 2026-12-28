using System.Text.Json.Nodes;
using Theseus.Model.Abstractions;
using Theseus.Model.Locks;

namespace Theseus.Tests.Locks.Runs;

/// <summary>Runs through the lock routes are recorded, with or without a lock, and a hidden scenario's command never is.</summary>
[TestFixture]
public class TestRunRecordingTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    private string _directory = string.Empty;
    private StubClock _clock = null!;
    private Dictionary<string, string> _files = null!;
    private LockBook _book = null!;
    private LockHttpApi _api = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-test-runs-{Guid.NewGuid():N}");
        _clock = new StubClock(Nine);
        _files = [];
        Open();
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private string RunsFile => Path.Combine(_directory, "test-runs.jsonl");

    private void Open()
    {
        _book = new LockBook(new LockStateStore(Path.Combine(_directory, "locks.json")), new LockHistory(Path.Combine(_directory, "locks-history.jsonl")),
            new AlwaysAlive(), _clock);
        _api = new LockHttpApi(_book, () => _clock.UtcNow,
            new TestRunRecorder(new TestRunBook(RunsFile), new ResultFilesInMemory(_files), () => _clock.UtcNow, card => card == "tests"));
    }

    private JsonObject Post(string verb, JsonObject body) => JsonNode.Parse(_api.Handle("POST", verb, body.ToJsonString()).Body!)!.AsObject();

    private JsonObject Ask(string command, string card = "tests", bool noLock = true, string? scenario = null, string cwd = @"C:\shop") => Post("request", new JsonObject
    {
        ["who"] = card,
        ["purpose"] = "secret label",
        ["card"] = card,
        ["command"] = command,
        ["commit"] = "abc1234def",
        ["reason"] = "secret reason",
        ["noLock"] = noLock ? "true" : null,
        ["scenario"] = scenario,
        ["cwd"] = cwd,
    });

    private string Start(string command, string card = "tests", bool noLock = true, string? scenario = null, string? dirty = null, string cwd = @"C:\shop")
    {
        string token = Ask(command, card, noLock, scenario, cwd)["token"]!.GetValue<string>();
        JsonObject attached = Post("attach", new JsonObject
        {
            ["token"] = token,
            ["pid"] = 1,
            ["command"] = command,
            ["commit"] = "abc1234def",
            ["dirty"] = dirty,
            ["scenario"] = scenario,
        });
        Assert.That(attached["status"]!.GetValue<string>(), Is.EqualTo("granted"), attached.ToJsonString());

        return token;
    }

    private JsonObject End(string token, int exit, params string[] results) =>
        Post("finish", new JsonObject { ["token"] = token, ["exit"] = exit, ["results"] = string.Join('\n', results) });

    [Test]
    public void AJUnitFile_IsKeptAsTheFolderItRanIn()
    {
        _files["junit.xml"] = "<testsuites><testsuite name=\"app\"><testcase classname=\"App\" name=\"renders\"/></testsuite></testsuites>";

        End(Start("npm test", cwd: @"C:\shop\ui"), 0, "junit.xml");
        End(Start("npm test", cwd: @"C:\shop\api"), 0, "junit.xml");

        Assert.That(new TestRunBook(RunsFile).Of("tests").Select(run => run.Suites!.Single().Assembly), Is.EqualTo(new[] { @"C:\shop\ui", @"C:\shop\api" }));
    }

    private TestRun Recorded(string card = "tests") => new TestRunBook(RunsFile).Of(card).Single();

    [TestCase("dotnet test Shop.UnitTests", true)]
    [TestCase("dotnet test Shop.Api.Tests", false)]
    public void ARun_IsRecordedAlike_WithoutALockAndWithOne(string command, bool noLock)
    {
        _files["r.trx"] = new TrxText("shop.dll", ("Adds", "Passed"), ("Divides", "Failed")).Text;

        JsonObject ended = End(Start(command, noLock: noLock), 1, "r.trx");
        TestRun run = Recorded();

        Assert.Multiple(() =>
        {
            Assert.That((run.Card, run.Commit, run.Command, run.ExitCode), Is.EqualTo(("tests", "abc1234def", command, (int?)1)));
            Assert.That(run.ResultFiles, Is.EqualTo(new[] { "r.trx" }));
            Assert.That((run.Executed, run.Failed), Is.EqualTo((2, 1)));
            Assert.That(ended["recorded"]!.GetValue<string>(), Is.EqualTo("2 run, 1 failed, exit 1"));
            Assert.That(ended["run"]!.GetValue<string>(), Is.EqualTo(run.Id));
            Assert.That(_book.Snapshot(), Is.Empty);
        });
    }

    [Test]
    public void ARunWithoutALock_RunsBesideAHeldTestsLock()
    {
        _book.Request(new LockRequest(LockNames.Tests, "other", "suite", HoldMode.Process));

        Assert.That(Ask("dotnet test Shop.UnitTests")["status"]!.GetValue<string>(), Is.EqualTo("granted"));
    }

    [TestCase("dotnet test Shop.Api.Tests")]
    [TestCase("dotnet build Shop.sln")]
    [TestCase("docker compose build web")]
    public void ACommandThatNeedsSomethingShared_IsRefusedWithoutTheLock(string command)
    {
        JsonObject answer = Ask(command);

        Assert.That(answer["status"]!.GetValue<string>(), Is.EqualTo("refused"));
        Assert.That(answer["detail"]!.GetValue<string>(), Does.Contain("without --no-lock"));
    }

    [Test]
    public void ARunThatOutlivesARestart_IsRecordedWhole()
    {
        string token = Start("dotnet test Shop.UnitTests");

        Open();
        End(token, 0);

        Assert.That(Recorded().ExitCode, Is.Zero);
        Assert.That(File.ReadLines(RunsFile).Count(), Is.EqualTo(2));
    }

    [Test]
    public void ARunThatBrokeOff_MayBeReplaced_ButOneThatRanItsTestsMayNot()
    {
        End(Start("dotnet test Shop.Typo.UnitTests"), 1);
        string broken = Recorded().Id;
        string right = Ask("dotnet test Shop.UnitTests")["token"]!.GetValue<string>();

        Assert.That(Replace(right, broken)["status"]!.GetValue<string>(), Is.EqualTo("granted"));

        _files["r.trx"] = new TrxText("shop.dll", ("Adds", "Failed")).Text;
        string failed = End(right, 1, "r.trx")["run"]!.GetValue<string>();
        string another = Ask("dotnet test Shop.Other.UnitTests")["token"]!.GetValue<string>();

        Assert.That(Replace(another, failed)["detail"]!.GetValue<string>(), Does.Contain("so its result stands"));
        Assert.That(Replace(another, "nosuch")["detail"]!.GetValue<string>(), Does.Contain("nothing to replace"));
    }

    [TestCase("fff9999", null, "only a run on that commit replaces it")]
    [TestCase("abc1234def", "true", "would not count")]
    public void AReplacementThatCouldNotCount_IsRefused(string commit, string? dirty, string why)
    {
        End(Start("dotnet test Shop.Typo.UnitTests"), 1);
        string right = Ask("dotnet test Shop.UnitTests")["token"]!.GetValue<string>();

        Assert.That(Replace(right, Recorded().Id, commit, dirty)["detail"]!.GetValue<string>(), Does.Contain(why));
    }

    [TestCase(null)]
    [TestCase("sign-in")]
    public void OneCommandInTwoFolders_IsTwoCommands_AndInOneFolderIsOne(string? scenario)
    {
        foreach (string folder in new[] { @"C:\shop\ui", @"C:\shop\api", @"C:\shop\api" })
        {
            string token = Ask("npm test", scenario: scenario, cwd: folder)["token"]!.GetValue<string>();
            Post("attach", new JsonObject { ["token"] = token, ["pid"] = 1, ["command"] = "npm test", ["commit"] = "abc1234def", ["scenario"] = scenario });
            End(token, 0);
        }

        Assert.That(new TestRunBook(RunsFile).Of("tests").Select(run => run.CommandKey).Distinct().Count(), Is.EqualTo(2));
    }

    private JsonObject Replace(string token, string run, string commit = "abc1234def", string? dirty = null) =>
        Post("attach", new JsonObject { ["token"] = token, ["pid"] = 1, ["commit"] = commit, ["dirty"] = dirty, ["replaces"] = run });

    [Test]
    public void ARunThatNeverEnds_StaysNotFinished()
    {
        Start("dotnet test Shop.UnitTests");

        Assert.That(Recorded().BrokeOff, Is.True);
        Assert.That(Recorded().Figures, Is.EqualTo("not finished"));
    }

    [Test]
    public void ARunWithNoReadableResultFile_HasItsExitCodeAndNoCounts()
    {
        End(Start("npm test"), 0, "missing.xml");

        Assert.That(Recorded().Suites, Is.Null);
        Assert.That(Recorded().Passed, Is.True);
    }

    [Test]
    public void ARunWhoseFilterMatchedNothing_DidNotPass()
    {
        _files["r.trx"] = new TrxText("shop.dll").Text;
        End(Start("dotnet test Shop.UnitTests"), 0, "r.trx");

        Assert.That(Recorded().Passed, Is.False);
    }

    [Test]
    public void ARunOnAChangedTree_SaysSo()
    {
        Start("dotnet test Shop.UnitTests", dirty: "true");

        Assert.That(Recorded().HasUncommittedChanges, Is.True);
    }

    [Test]
    public void AHiddenScenario_LeavesNothingOfWhatItRunsInAnyFileOrListing()
    {
        _files["secret.trx"] = new TrxText("secret.dll", ("SecretTest", "Failed")).Text;
        string token = Start("dotnet test Shop.UnitTests --filter SecretTest", scenario: "sign-in");
        string listed = _api.Handle("GET", string.Empty, string.Empty).Body!;

        End(token, 1, "secret.trx");
        listed += _api.Handle("GET", string.Empty, string.Empty).Body!;
        string kept = string.Concat(Directory.GetFiles(_directory).Select(File.ReadAllText));

        Assert.Multiple(() =>
        {
            Assert.That(kept + listed, Does.Not.Contain("secret").IgnoreCase);
            Assert.That(Recorded().Scenario, Is.EqualTo("sign-in"));
            Assert.That((Recorded().Executed, Recorded().Failed, Recorded().ExitCode), Is.EqualTo((1, 1, (int?)1)));
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    public void TwoCommandsUnderOneLabel_SideBySide_AreTwoRuns(bool noLock)
    {
        const string theseus = "dotnet test tests/Theseus.{0}.Tests";
        string first = Ask(string.Format(theseus, "Model"), noLock: noLock)["token"]!.GetValue<string>();
        string second = Ask(string.Format(theseus, "App"), noLock: noLock)["token"]!.GetValue<string>();

        Assert.That(second, Is.Not.EqualTo(first));
    }

    [Test]
    public void ASecondCommandOfOneScenario_WaitsForTheFirst_SoNeitherResultIsLost()
    {
        Start("dotnet test Shop.UnitTests --filter A", scenario: "sign-in");

        Assert.That(Ask("dotnet test Shop.UnitTests --filter B", scenario: "sign-in")["status"]!.GetValue<string>(), Is.EqualTo("refused"));
    }

    [Test]
    public void AQueuedScenariosGrant_SaysHowToRunIt_WithoutItsCommand()
    {
        LockGrantNotice notice = new("t", "tests", "s", "tests", "hidden scenario sign-in", "hidden scenario sign-in", Nine, Nine.AddMinutes(10)) { Scenario = "sign-in" };

        Assert.That(notice.Text, Does.Contain("run --token t --scenario \"sign-in\" -- <the command you queued for>"));
    }

    [Test]
    public void AHiddenScenario_IsRefusedToACardThatDoesNotCheck()
    {
        Assert.That(Ask("dotnet test Shop.UnitTests", card: "builder", scenario: "sign-in")["status"]!.GetValue<string>(), Is.EqualTo("refused"));
    }

    [Test]
    public void AScenarioNamedOnlyWhenTheRunStarts_IsRefused_SoItsCommandIsNotRecorded()
    {
        string token = Ask("dotnet test Shop.UnitTests")["token"]!.GetValue<string>();

        JsonObject attached = Post("attach", new JsonObject { ["token"] = token, ["pid"] = 1, ["command"] = "secret", ["scenario"] = "sign-in" });

        Assert.That(attached["status"]!.GetValue<string>(), Is.EqualTo("refused"));
        Assert.That(File.Exists(RunsFile), Is.False);
    }

    [Test]
    public void OnlyACheckingCardsRun_KeepsWhichTestsRan()
    {
        _files["r.trx"] = new TrxText("shop.dll", ("Adds", "Passed")).Text;
        End(Start("dotnet test Shop.UnitTests", card: "builder"), 0, "r.trx");
        End(Start("dotnet test Shop.UnitTests"), 0, "r.trx");

        Assert.That(Recorded("builder").Suites!.Single().Tests, Is.Empty);
        Assert.That(Recorded().Suites!.Single().Tests, Has.Count.EqualTo(1));
    }

    private sealed class StubClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private sealed class AlwaysAlive : ILockLiveness
    {
        public string? StartOf(int processId) => "start";

        public bool IsSessionAlive(string sessionId) => true;
    }
}
