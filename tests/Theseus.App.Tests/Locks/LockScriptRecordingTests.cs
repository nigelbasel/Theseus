using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Theseus.App.Services;
using Theseus.Infrastructure.Persistence.Locks;
using Theseus.Model.Abstractions;
using Theseus.Model.Attention;
using Theseus.Model.Locks;
using Theseus.Model.Mcp;
using Theseus.Model.Sessions;
using Theseus.Tests.Architecture;

namespace Theseus.Tests.Locks;

/// <summary>
/// What the client script has Theseus record, under Git Bash against a real server. The "dotnet" on its path is a script
/// that says what it was given and writes a trx, so no build is needed.
/// </summary>
[TestFixture]
public class LockScriptRecordingTests
{
    private const string GitBash = @"C:\Program Files\Git\bin\bash.exe";

    private const string StandInDotnet = """
        #!/usr/bin/env bash
        echo "GIVEN: $*"
        while [ $# -gt 0 ]; do
          [ "$1" = "--results-directory" ] && cp "$SAMPLE_TRX" "$2/result.trx"
          shift
        done
        exit 1
        """;

    private string _directory = string.Empty;
    private string _repo = string.Empty;
    private McpHttpServer _server = null!;
    private LockBook _book = null!;
    private int _port;

    [SetUp]
    public void SetUp()
    {
        if (!File.Exists(GitBash))
        {
            Assert.Ignore("Git Bash is not installed here.");
        }

        _directory = Path.Combine(Path.GetTempPath(), $"theseus-lock-recording-{Guid.NewGuid():N}");
        _repo = Path.Combine(_directory, "repo");
        Directory.CreateDirectory(_repo);
        Directory.CreateDirectory(Path.Combine(_directory, "bin"));
        File.WriteAllText(Path.Combine(_directory, "sample.trx"), new TrxText("shop.dll", ("Adds", "Passed"), ("Divides", "Failed")).Text);
        File.WriteAllText(Path.Combine(_directory, "bin", "dotnet"), StandInDotnet.ReplaceLineEndings("\n"));
        Bash("git init -q . && git -c user.name=t -c user.email=t@example.com commit -q --allow-empty -m first");
        _port = FreePort();
        Serve();
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_server is not null)
        {
            await _server.DisposeAsync();
        }

        if (Directory.Exists(_directory))
        {
            foreach (string file in Directory.GetFiles(_directory, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(_directory, recursive: true);
        }
    }

    private void Serve()
    {
        _book = new LockBook(
            new LockStateStore(Path.Combine(_directory, "locks.json")),
            new LockHistory(Path.Combine(_directory, "locks-history.jsonl")),
            new RegistryLockLiveness(new ProcessProbe(), new NoSessions(), new SystemClock()),
            new SystemClock(),
            memory: new PlentyOfMemory());
        TestRunRecorder runs = new(new TestRunBook(RunsFile), new TestResultFiles(), () => DateTimeOffset.UtcNow, card => card == "tests");
        McpHandler handler = new(new WorkLog(Path.Combine(_directory, "work.jsonl")), () => [], _ => null, () => DateTimeOffset.UtcNow);

        _server = new McpHttpServer(handler, _port, new LocalRequestGate(), new LockHttpApi(_book, () => DateTimeOffset.UtcNow, runs));
        Assert.That(_server.Start(), Is.True);
    }

    private string RunsFile => Path.Combine(_directory, "test-runs.jsonl");

    private TestRun Recorded => new TestRunBook(RunsFile).Of("tests").Single();

    [Test]
    public void ADotnetTest_GetsAResultFile_AndItsCountsCommitAndExitCodeAreRecorded()
    {
        (int exitCode, string output) = Script("run me suite --no-lock -- dotnet test Shop.UnitTests --no-build");
        string head = Bash("git rev-parse HEAD").Output.Trim();

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(1), output);
            Assert.That(output, Does.Contain("GIVEN: test --logger trx --results-directory "));
            Assert.That(output, Does.Contain("NO LOCK TAKEN"));
            Assert.That(output, Does.Contain($"Recorded by Theseus: 2 run, 1 failed, exit 1 (run {Recorded.Id})."));
            Assert.That((Recorded.Commit, Recorded.Command, Recorded.ExitCode), Is.EqualTo((head, "dotnet test Shop.UnitTests --no-build", (int?)1)));
            Assert.That((Recorded.Executed, Recorded.Failed, Recorded.HasUncommittedChanges), Is.EqualTo((2, 1, false)));
            Assert.That(Recorded.ResultFiles, Is.EqualTo(new[] { "result.trx" }));
            Assert.That(Directory.Exists(output.Split("--results-directory ")[1].Split(' ')[0]), Is.False, "the script's own folder goes once it is read");
        });
    }

    [Test]
    public void ALockedRun_IsRecordedTheSame()
    {
        (int _, string output) = Script("run me suite -- dotnet test Shop.Api.Tests");

        Assert.That(output, Does.Contain("LOCK HELD"));
        Assert.That((Recorded.Executed, Recorded.Failed, Recorded.ExitCode), Is.EqualTo((2, 1, (int?)1)), output);
    }

    [Test]
    public void ItsOwnTrxLoggerAndFolder_AreLeftAsTheyAre()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "own"));

        (int _, string output) = Script("run me suite --no-lock -- dotnet test Shop.UnitTests --logger trx --results-directory ../own");

        Assert.That(output, Does.Contain("GIVEN: test Shop.UnitTests --logger trx --results-directory ../own"));
        Assert.That(Recorded.Executed, Is.EqualTo(2), output);
    }

    [Test]
    public void ARepoOnTheOtherTestPlatform_GetsNoLoggerItWouldRefuse()
    {
        File.WriteAllText(Path.Combine(_repo, "global.json"), "{ \"test\": { \"runner\": \"Microsoft.Testing.Platform\" } }");

        (int _, string output) = Script("run me suite --no-lock -- dotnet test Shop.UnitTests");

        Assert.That(output, Does.Contain("GIVEN: test Shop.UnitTests"));
        Assert.That(Recorded.Suites, Is.Null);
        Assert.That(Recorded.HasUncommittedChanges, Is.True);
    }

    [Test]
    public void ANamedResultFile_IsReadOnlyWhenTheRunWroteIt()
    {
        File.WriteAllText(Path.Combine(_directory, "old.xml"), "<testsuite name='a'><testcase classname='a' name='stale'/></testsuite>");
        File.SetLastWriteTimeUtc(Path.Combine(_directory, "old.xml"), DateTime.UtcNow.AddHours(-1));

        (int _, string output) = Script("run me suite --no-lock --results ../old.xml --results ../new.xml -- cp ../sample.trx ../new.xml");

        Assert.That(Recorded.ResultFiles, Is.EqualTo(new[] { "new.xml" }), output);
        Assert.That(Recorded.Executed, Is.EqualTo(2));
    }

    [Test]
    public void AHiddenScenario_IsRecordedByItsExitCode_AndItsCommandAndTestsAreNowhere()
    {
        (int _, string output) = Script("run me scenario --no-lock --scenario \"sign in\" -- dotnet test Shop.UnitTests --filter Divides");

        string kept = string.Concat(Directory.GetFiles(_directory, "*.json*").Select(File.ReadAllText));
        string results = output.Split("--results-directory ")[1].Split(' ')[0];

        Assert.That((Recorded.Scenario, Recorded.Passed), Is.EqualTo(("sign in", false)), output);
        Assert.That(kept, Does.Not.Contain("Divides"));
        Assert.That(Directory.Exists(results), Is.False);
    }

    [Test]
    public void ACommandThatNeedsALock_IsRefusedWithNoLock_AndIsNotRun()
    {
        (int exitCode, string output) = Script("run me suite --no-lock -- dotnet test Shop.Api.Tests");

        Assert.That(exitCode, Is.Not.Zero);
        Assert.That(output, Does.Not.Contain("GIVEN"));
        Assert.That(output, Does.Contain("without --no-lock"));
    }

    [TestCase("")]
    [TestCase("--scenario \"sign in\" ")]
    public void AWrongReplaces_LetsGoOfItsTicket_SoTheRightOneRunsAtOnce(string scenario)
    {
        Script($"run me suite --no-lock {scenario}-- bash -c 'exit 4'");
        string broken = Recorded.Id;

        (int refused, string first) = Script($"run me suite --no-lock {scenario}--replaces nosuch -- cp ../sample.trx ../new.xml");
        Assert.That(refused, Is.EqualTo(5), first);
        Assert.That(_book.Snapshot(), Is.Empty);

        (int exitCode, string second) = Script($"run me suite --no-lock {scenario}--replaces {broken} -- cp ../sample.trx ../new.xml");
        Assert.That(exitCode, Is.Zero, second);
        Assert.That(new TestRunBook(RunsFile).Of("tests")[^1].Replaces, Is.EqualTo(broken));
    }

    [Test]
    public void AWrongReplacesOnAQueuedToken_SaysTheTokenStillStands()
    {
        string token = Script("wait me suite --no-lock -- cp ../sample.trx ../new.xml").Output.Split("Token: ")[1].Split('\n')[0].Trim();

        (int _, string refused) = Script($"run --token {token} --replaces nosuch -- cp ../sample.trx ../new.xml");
        (int exitCode, string output) = Script($"run --token {token} -- cp ../sample.trx ../new.xml");

        Assert.That(refused, Does.Contain($"Token {token} still stands"));
        Assert.That(exitCode, Is.Zero, output);
    }

    [Test]
    public async Task ARunThatEndsWhileTheseusRestarts_IsStillRecorded()
    {
        Task<(int ExitCode, string Output)> run = LongRun(finishWait: "60");
        await _server.DisposeAsync();
        File.WriteAllText(Path.Combine(_directory, "go"), string.Empty);
        await Task.Delay(TimeSpan.FromSeconds(1));
        Serve();

        (int exitCode, string output) = await run;

        Assert.That(exitCode, Is.EqualTo(3), output);
        Assert.That(Recorded.ExitCode, Is.EqualTo(3), output);
    }

    [Test]
    public async Task ARunThatCannotBeRecorded_SaysSo_AndKeepsItsExitCode()
    {
        Task<(int ExitCode, string Output)> run = LongRun(finishWait: "0");
        await _server.DisposeAsync();
        File.WriteAllText(Path.Combine(_directory, "go"), string.Empty);

        (int exitCode, string output) = await run;

        Assert.That(exitCode, Is.EqualTo(3), output);
        Assert.That(output, Does.Contain("NOT RECORDED"));
        Assert.That(Recorded.Figures, Is.EqualTo("not finished"));
    }

    [Test]
    public async Task ARunWhoseTicketWasReleasedMeanwhile_IsSaidNotToBeRecorded()
    {
        Task<(int ExitCode, string Output)> run = LongRun(finishWait: "0");
        _book.Release(_book.Snapshot().Single().Token);
        File.WriteAllText(Path.Combine(_directory, "go"), string.Empty);

        (int exitCode, string output) = await run;

        Assert.That(exitCode, Is.EqualTo(3), output);
        Assert.That(output, Does.Contain("NOT RECORDED: Theseus did not confirm"));
    }

    private Task<(int ExitCode, string Output)> LongRun(string finishWait)
    {
        Task<(int ExitCode, string Output)> run = Task.Run(() => Script(
            "run me suite --no-lock -- bash -c 'touch ../started; while [ ! -f ../go ]; do sleep 0.1; done; exit 3'",
            ("NDC_TEST_LOCK_FINISH_WAIT", finishWait)));

        Assert.That(() => File.Exists(Path.Combine(_directory, "started")), Is.True.After(30_000, 50));

        return run;
    }

    private (int ExitCode, string Output) Script(string arguments, params (string Name, string Value)[] environment)
    {
        string script = Path.Combine(new SourceTree().Root, "tools", "locks", "ndc-test-lock.sh").Replace('\\', '/');

        return Bash($"\"{script}\" {arguments}", environment);
    }

    private (int ExitCode, string Output) Bash(string commandLine, params (string Name, string Value)[] environment)
    {
        ProcessStartInfo start = new(GitBash)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = _repo,
        };

        start.ArgumentList.Add("-c");
        start.ArgumentList.Add($"PATH=\"$(cygpath -u \"$STAND_IN_BIN\"):$PATH\"; {commandLine}");

        // Whoever runs the tests may have set their own.
        foreach (string inherited in start.Environment.Keys.Where(name => name.StartsWith("NDC_TEST_LOCK_", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            start.Environment.Remove(inherited);
        }

        start.Environment["STAND_IN_BIN"] = Path.Combine(_directory, "bin");
        start.Environment["SAMPLE_TRX"] = Path.Combine(_directory, "sample.trx").Replace('\\', '/');
        start.Environment["THESEUS_LOCKS_URL"] = $"http://localhost:{_port}/locks";
        start.Environment["THESEUS_LOCK_TOKENS_DIR"] = Path.Combine(_directory, "lock-tokens").Replace('\\', '/');
        start.Environment["NDC_TEST_LOCK_DIR"] = Path.Combine(_directory, "legacy.lock").Replace('\\', '/');
        start.Environment["THESEUS_CARD"] = "tests";
        start.Environment.Remove("THESEUS_SESSION_ID");

        foreach ((string name, string value) in environment)
        {
            start.Environment[name] = value;
        }

        using Process process = Process.Start(start)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit(TimeSpan.FromMinutes(2)))
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail($"The script did not finish: {commandLine}");
        }

        return (process.ExitCode, output.Result + error.Result);
    }

    private static int FreePort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();

        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private sealed class PlentyOfMemory : IMachineMemory
    {
        public MemoryReading? Read() => new(60 * MemorySize.Gigabyte, 64 * MemorySize.Gigabyte);

        public IReadOnlyList<MemoryConsumer> Biggest(int count) => [];
    }

    private sealed class NoSessions : IClaudeSessionRegistry
    {
        public SessionRegistrySnapshot Read() => SessionRegistrySnapshot.Empty;
    }
}
