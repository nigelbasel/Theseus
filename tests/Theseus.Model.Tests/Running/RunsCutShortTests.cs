using Theseus.Model.Abstractions;
using Theseus.Model.Breakers;
using Theseus.Model.Budgets;
using Theseus.Model.Domain;
using Theseus.Model.Launching;
using Theseus.Model.Persistence;
using Theseus.Model.Running;
using Theseus.Model.Settings;

namespace Theseus.Tests.Running;

[TestFixture]
public class RunsCutShortTests
{
    private readonly List<FakeHeadlessProcess> _processes = [];
    private readonly List<int> _ended = [];
    private string _folder = null!;
    private string? _processStart;
    private Func<bool> _ends = () => true;
    private readonly List<string> _refused = [];
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));

    [SetUp]
    public void Fresh()
    {
        _processes.Clear();
        _ended.Clear();
        _refused.Clear();
        _ends = () => true;
        _processStart = "started then";
        _folder = Directory.CreateTempSubdirectory("theseus-cut-short").FullName;
    }

    [TearDown]
    public void Remove() => Directory.Delete(_folder, recursive: true);

    private RunLedger Ledger() => new(Path.Combine(_folder, "run-ledger.jsonl"));

    private HeadlessRunner Theseus(Action<RunRecord>? ended = null) =>
        new(Ledger(), () => TheseusSettings.Default, _clock, (request, line, exited) =>
        {
            FakeHeadlessProcess process = new(request, line, exited);
            _processes.Add(process);

            return process;
        }, Path.Combine(_folder, "runs"), TimeZoneInfo.Utc)
        {
            Heads = _ => new Dictionary<string, string>(),
            InBackground = work => work(),
            Ended = ended,
            StartOf = _ => _processStart,
            EndLeftBehind = process =>
            {
                _ended.Add(process);

                return _ends();
            },
            Refused = (_, detail) => _refused.Add(detail),
        };

    private static HeadlessSubmission Submission() =>
        new(new Workstream("card", "CARD", "#208DD7", false, @"C:\work", [], "Carry on.", 0, "New", false, false, false, null, [], null,
                DateTimeOffset.UnixEpoch) { Project = "proj" },
            new LaunchSpec("session-card", LaunchMode.FirstRun, @"C:\claude.exe", @"C:\work", "card", "Read your brief.", []),
            RunReason.Owner, "Write your handoff and stop.");

    private void CutShort()
    {
        Theseus().Submit(Submission());
        _processes[0].Writes(StreamLines.Init);
        _processes[0].Writes(StreamLines.Text("m1", "working", output: 40, input: 60));
    }

    [Test]
    public void ARunStillGoingWhenTheseusExits_IsRecordedAtTheNextStart_WithWhatItSpent()
    {
        CutShort();

        Theseus().RecordRunsCutShort();

        RunRecord record = Ledger().Read().Single();
        Assert.That(record.Outcome, Is.EqualTo(RunOutcome.CutShort));
        Assert.That(record.Workstream, Is.EqualTo("card"));
        Assert.That(record.Tokens.Counted, Is.EqualTo(100));
    }

    [Test]
    public void ARunThatHadEndedATurn_IsRecordedWithThatTurnsCost()
    {
        CutShort();
        _processes[0].Writes(StreamLines.Result(0.75m));

        Theseus().RecordRunsCutShort();

        Assert.That(Ledger().Read().Single().CostUsd, Is.EqualTo(0.75m));
    }

    [Test]
    public void ItsCardShowsWhatBecameOfIt()
    {
        CutShort();
        RunRecord? told = null;
        HeadlessRunner next = Theseus(record => told = record);

        next.RecordRunsCutShort();

        Assert.That(HeadlessFace.For(next.StateOf("card"), _clock.UtcNow, TimeZoneInfo.Utc), Does.Contain("Theseus closed while it was going"));
        Assert.That(told?.Outcome, Is.EqualTo(RunOutcome.CutShort));
    }

    [Test]
    public void ItsProcess_IsEnded_WhenItIsStillGoing()
    {
        CutShort();

        Theseus().RecordRunsCutShort();

        Assert.That(_ended, Is.EqualTo(new[] { 4242 }));
    }

    [Test]
    public void AnotherProcessWithItsId_IsLeftAlone()
    {
        CutShort();
        _processStart = "started later";

        Theseus().RecordRunsCutShort();

        Assert.That(_ended, Is.Empty);
        Assert.That(Ledger().Read(), Has.Count.EqualTo(1));
    }

    [Test]
    public void ItIsRecordedOnce()
    {
        CutShort();

        Theseus().RecordRunsCutShort();
        Theseus().RecordRunsCutShort();

        Assert.That(Ledger().Read(), Has.Count.EqualTo(1));
    }

    [Test]
    public void ARunThatEnded_IsNotRecordedAgain()
    {
        CutShort();
        _processes[0].Completes(0.5m);

        Theseus().RecordRunsCutShort();

        Assert.That(Ledger().Read().Single().Outcome, Is.EqualTo(RunOutcome.Completed));
        Assert.That(_ended, Is.Empty);
    }

    [Test]
    public void ItIsEnded_BeforeItsCardRunsAgain()
    {
        CutShort();

        Theseus().Submit(Submission());

        Assert.That(_ended, Is.EqualTo(new[] { 4242 }));
        Assert.That(_processes, Has.Count.EqualTo(2));
    }

    [TestCase("{}")]
    [TestCase("{\"Start\":null}")]
    [TestCase("{\"Start\":{\"RunId\":\"7d1c7f0e-3c52-4a0e-9a55-0e3c1f1b7a11\",\"Workstream\":\"card\"}}")]
    [TestCase("not json")]
    public void ADamagedLine_NeitherStopsACardStarting_NorHidesTheRunAfterIt(string line)
    {
        Directory.CreateDirectory(Path.Combine(_folder, "runs"));
        File.WriteAllText(Path.Combine(_folder, "runs", "begun.jsonl"), line + "\n");
        CutShort();

        Theseus().Submit(Submission());

        Assert.That(_processes, Has.Count.EqualTo(2));
        Assert.That(Ledger().Read().Select(run => run.Tokens.Counted), Does.Contain(100));
    }

    [Test]
    public void WhileItsProcessCannotBeEnded_ItIsNotRecorded_AndItsCardIsRefused()
    {
        CutShort();
        _ends = () => throw new System.ComponentModel.Win32Exception("access denied");
        HeadlessRunner next = Theseus();

        next.Submit(Submission());

        Assert.That(_processes, Has.Count.EqualTo(1));
        Assert.That(Ledger().Read(), Is.Empty);
        Assert.That(_refused.Single(), Does.Contain("process 4242"));
        Assert.That(next.Running, Is.Zero);
    }

    [Test]
    public void WhileItsProcessHasNotExited_ItsCardIsRefused_AndStartsOnceItHas()
    {
        CutShort();
        _ends = () => false;
        HeadlessRunner next = Theseus();
        next.Submit(Submission());
        _ends = () => true;

        next.Submit(Submission());

        Assert.That(_refused, Has.Count.EqualTo(1));
        Assert.That(_processes, Has.Count.EqualTo(2));
        Assert.That(Ledger().Read().Single().Outcome, Is.EqualTo(RunOutcome.CutShort));
    }

    [Test]
    public void ARunOfThisTheseus_IsNotTakenForOneCutShort()
    {
        HeadlessRunner runner = Theseus();
        runner.Submit(Submission());

        runner.RecordRunsCutShort();

        Assert.That(_ended, Is.Empty);
        Assert.That(Ledger().Read(), Is.Empty);
    }

    [Test]
    public void ARunThatCannotBeNotedAsBegun_IsWarnedOfByItsCard()
    {
        string begun = Path.Combine(_folder, "begun.jsonl");
        using FileStream held = new(begun, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        List<string> warned = [];
        HeadlessRunStart start = new(Guid.NewGuid(), "card", "proj", "session", RunReason.Owner, new RunLimits(null, null, null, BudgetLimit.RunCost, null, 90), "Stop.");
        RunsCutShort cutShort = new(Ledger(), new JsonLinesLog<RunUnderWay>(begun), _ => throw new InvalidOperationException(),
            _ => _processStart, _ => true, (_, said) => warned.Add(said));

        cutShort.Began(new HeadlessRun(start, new RecordingInput(), _clock.UtcNow), 4242);

        Assert.That(warned.Single(), Does.Contain("headless run of card will not be recorded"));
    }

    [Test]
    public void ItTripsNoBreaker()
    {
        CutShort();

        Theseus().RecordRunsCutShort();

        Assert.That(BreakerJudge.After(Ledger().Read(), new BreakerSettings(NoProgress: 1, Crashes: 1), _clock.UtcNow), Is.Null);
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; } = now;
    }
}
