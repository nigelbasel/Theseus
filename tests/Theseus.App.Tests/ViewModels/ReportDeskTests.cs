using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Locks;
using Theseus.Model.Markdown;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// The report desk: a report between steps is accepted by Theseus when its card reports, the finished one waits for the
/// user, and a send-back reaches its card as its next instruction and its lead in events().
/// </summary>
[TestFixture]
public class ReportDeskTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);
    private const string Table = "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n";

    private readonly List<string> _acceptedBetween = [];
    private readonly List<(string Card, string Text)> _delivered = [];
    private readonly List<(string Card, string Text)> _logged = [];
    private List<Link> _links = [];
    private bool _coding;
    private bool _converged;
    private string? _recorded;
    private readonly List<TestRun> _runs = [];
    private readonly System.Collections.Concurrent.ConcurrentQueue<int> _runsReadOn = [];
    private readonly HashSet<string> _running = [];
    private WorkstreamRole _role;
    private ProjectFileReading _reading = Reading();
    private readonly List<string> _notices = [];
    private Func<string, Task<IReadOnlyList<DiagramFault>>>? _diagramFaults;
    private string _folder = string.Empty;
    private string _plan = Plan();

    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("report-desk").FullName;
        _acceptedBetween.Clear();
        _delivered.Clear();
        _logged.Clear();
        _links = [];
        _coding = false;
        _converged = false;
        _recorded = null;
        _runs.Clear();
        _running.Clear();
        _role = WorkstreamRole.None;
        _reading = Reading();
        _plan = Plan();
        _notices.Clear();
        _diagramFaults = null;
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    private static ProjectFileReading Reading(string criterion = "- [ ] One.") => ProjectFileReader.Read("p", Plan(criterion));

    private static string Plan(string criterion = "- [ ] One.") => TestProjectsFolder.ProjectText("P", body:
        $"## Phase 1: Easy (Under way)\n\n### Objective 1.1: Plan (Under way)\n{criterion}\n\n**Pipeline:** freeform\n" + Table
        + "| first | first | nigel/first | Theseus |\n| second | second | nigel/second | Theseus |\n");

    private static Link Report(string from) =>
        new($"lk-{from}", LinkKind.ReportsBack, from, "lead", Nine, "board",
            LatestReport: new LinkReport(Nine, "session", $@"C:\work\{from}\REPORT.md", "Done.", "done"));

    private ReportDesk Desk(PassageNoteBook? notes = null) => new(new ReportDeskShell
    {
        Links = () => _links,
        OpenFile = _ => { },
        Notice = _notices.Add,
        DiagramFaultsIn = _diagramFaults,
        TitleOf = key => key == "first" ? "First step" : key,
        AcceptBetweenSteps = id =>
        {
            _acceptedBetween.Add(id);

            return null;
        },
        Confirm = _ => null,
        Reject = (_, _) => null,
        ChangeProject = (project, change) => _plan = new PlanText(project, _plan).After(change),
        InBackground = (_, work) =>
        {
            work()();

            return Task.CompletedTask;
        },
        PieceEvents = () => null,
        Now = () => Nine,
        CardOfPiece = (_, slug) => slug,
        LogFor = (card, text) => _logged.Add((card, text)),
        Deliver = (card, text) =>
        {
            _delivered.Add((card, text));

            return $"{card} is told with its next turn.";
        },
        ChecksSummaryOf = _ => null,
        ChecksRecorded = _ => _recorded,
        RunsOf = _ =>
        {
            _runsReadOn.Enqueue(Environment.CurrentManagedThreadId);

            return _runs;
        },
        CheckStepOf = key => _coding ? new CheckStepFacts(key, key, key, _folder, string.Empty, string.Empty, Nine) : null,
        ChecksConverged = _ => _converged,
        MemberOf = key => new ProjectMember("p", key),
        ReadingOf = _ => _reading,
        IsRunning = _running.Contains,
        RoleOf = _ => _role,
    }, new SentBackBook(Path.Combine(_folder, "sent-back.json"), Path.Combine(_folder, "sent-back.history.jsonl"))) { Notes = notes };

    [TestCase("# First", true)]
    [TestCase("# Second", false)]
    public void AReportSentBackFromItsRow_TakesOnlyTheNotesOnWhatItSaysNow(string now, bool hasTheNote)
    {
        string document = Path.Combine(_folder, "REPORT.md");
        File.WriteAllText(document, now);
        _links = [Report("first") with { LatestReport = new LinkReport(Nine, "session", document, "Done.", "done") }];
        PassageNoteBook notes = Noted("lk-first");

        Desk(notes).SendBackUnread("lk-first", "Again.").Wait();

        Assert.That(_delivered.Single().Text.Contains("Whose?", StringComparison.Ordinal), Is.EqualTo(hasTheNote));
        Assert.That(notes.Unsent("lk-first", SpecIdentity.Hash("# First")), Is.Empty);
    }

    [Test]
    public void AReportThatCannotBeRead_GoesBackWithoutTheNotes_WhichAreKept_AndSaysSo()
    {
        _links = [Report("first") with { LatestReport = new LinkReport(Nine, "session", Path.Combine(_folder, "GONE.md"), "Done.", "done") }];
        PassageNoteBook notes = Noted("lk-first");

        Desk(notes).SendBackUnread("lk-first", "Again.").Wait();

        Assert.That(_delivered.Single().Text, Does.Contain("Again.").And.Not.Contain("Whose?"));
        Assert.That(notes.Unsent("lk-first", SpecIdentity.Hash("# First")), Has.Count.EqualTo(1));
        Assert.That(_notices.Single(), Does.StartWith("Sent back, without the notes you made on the report, since it could not be read. The notes are kept."));
    }

    [TestCase("# First", true)]
    [TestCase("# Second", false)]
    public void ASpecSentBackFromItsQuestion_TakesOnlyTheNotesOnTheVersionAskedAbout(string now, bool hasTheNote)
    {
        string reason = Desk(Noted("p/first")).WithNotes(new SpecAtGate("p", "first", SpecIdentity.Hash(now), now, new WorkstreamSource(null)), "Again.");

        Assert.That(reason.Contains("Whose?", StringComparison.Ordinal), Is.EqualTo(hasTheNote));
    }

    private PassageNoteBook Noted(string document)
    {
        PassageNoteBook notes = new(Path.Combine(_folder, "passage-notes.json"));
        notes.Keep(document, SpecIdentity.Hash("# First"), [new PassageNote("First", string.Empty, "Whose?")]);

        return notes;
    }

    [Test]
    public void AReportBetweenSteps_IsAcceptedByTheseus_WhenItsCardReports_AndIsNotTheUsers()
    {
        _links = [Report("first")];
        ReportDesk desk = Desk();

        desk.Reported("first");

        Assert.That(_acceptedBetween, Is.EqualTo(new[] { "lk-first" }));
        Assert.That(desk.IsOwnersToAccept(_links[0]), Is.False);
    }

    [Test]
    public async Task AReportBetweenSteps_WithADiagramThatDoesNotDraw_IsNotAcceptedByTheseus_AndTheUserIsTold()
    {
        DiagramFault fault = new(5, new DiagramProblem(3, "an arrow with nothing after it", "Parse error on line 4"));
        TaskCompletionSource<IReadOnlyList<DiagramFault>> checking = new();
        _diagramFaults = _ => checking.Task;
        _links = [ReportWithDiagram("first")];
        ReportDesk desk = Desk();

        desk.Reported("first");
        checking.SetResult([fault]);
        await Task.Yield();

        Assert.That(_acceptedBetween, Is.Empty);
        Assert.That(_notices, Is.EqualTo(new[] { $"First step's report was not accepted between steps: {fault.Sentence}" }));
    }

    [Test]
    public async Task AReportBetweenSteps_WhoseDiagramsAllDraw_IsAcceptedByTheseus()
    {
        _diagramFaults = _ => Task.FromResult<IReadOnlyList<DiagramFault>>([]);
        _links = [ReportWithDiagram("first")];
        ReportDesk desk = Desk();

        desk.Reported("first");
        await Task.Yield();

        Assert.That(_acceptedBetween, Is.EqualTo(new[] { "lk-first" }));
    }

    [Test]
    public async Task AStepsReport_ShowsTheRecordedFiguresBesideTheTestsCards()
    {
        _recorded = "Theseus recorded 9 run, 0 failed on abc1234. The Tests card reported 9 run, 0 failed.";
        _links = [Report("first")];

        Assert.That(await Shown("lk-first"), Does.Contain(_recorded));
    }

    [Test]
    public async Task AVerifiersReport_ShowsEachRecordedScenario_AndThatTheRestAreItsWord()
    {
        _role = WorkstreamRole.Verifier;
        _links = [Report("first")];

        Assert.That((await Shown("lk-first")).Single(), Does.Contain("the session's word"));

        _runs.Add(new TestRun("r", "first", "scenario", "abc1234", false, null, "k", Nine) { Scenario = "sign-in", ExitCode = 1, EndedUtc = Nine });

        Assert.That(await Shown("lk-first"), Is.EqualTo(new[]
        {
            "Theseus recorded the hidden scenario sign-in: failed (exit 1, with no result file to count tests from).",
            "A scenario in this report that is not named here is the session's word.",
        }));
    }

    [Test]
    public async Task AnObjectivesFinishedReport_ShowsItsVerifiersScenariosToo()
    {
        _role = WorkstreamRole.Verifier;
        _links = [Report("first") with { SatisfiedUtc = Nine }, Report("second")];
        _runs.Add(new TestRun("r", "first", "scenario", "abc1234", false, null, "k", Nine) { Scenario = "sign-in", ExitCode = 0, EndedUtc = Nine });

        Assert.That(await Shown("lk-second"), Does.Contain("Theseus recorded the hidden scenario sign-in: passed."));
    }

    [Test]
    public void OpeningAReport_ReadsNoRunsOnTheWindowsThread()
    {
        _role = WorkstreamRole.Verifier;
        _links = [Report("first")];
        ReportDesk desk = Desk();
        bool isShown = false;
        desk.Show = _ => isShown = true;
        desk.Open("lk-first");

        Assert.That(isShown, Is.True);
        Assert.That(_runsReadOn, Has.None.EqualTo(Environment.CurrentManagedThreadId));
    }

    private async Task<string[]> Shown(string linkId)
    {
        ReportDesk desk = Desk();
        ReportWindowViewModel? shown = null;
        desk.Show = window => shown = window;
        desk.Open(linkId);
        await shown!.LoadAsync(_ => "# Report\n");

        Assert.That(shown.HasSummary, Is.True, "the summary is what the user decides on, and the checks are only shown there");

        return FiguresIn(shown.Report);
    }

    private static string[] FiguresIn(ReportToRead report) =>
        [.. report.Summary!("# Report\n").Text.Split("## Review and tests")[1].Split('\n').Where(line => line.StartsWith("- ", StringComparison.Ordinal)).Select(line => line[2..])];

    private Link ReportWithDiagram(string from)
    {
        string document = Path.Combine(_folder, $"{from}-REPORT.md");
        File.WriteAllText(document, "# Report\n\nThe flow:\n\n```mermaid\nflowchart TB\n  A -->\n```\n");

        return Report(from) with { LatestReport = Report(from).LatestReport! with { Document = document } };
    }

    [Test]
    public void ACodingStepsReport_WaitsForItsChecks_AndIsAcceptedWhenAPassLeavesThemAgreeing()
    {
        _coding = true;
        _links = [Report("first")];
        ReportDesk desk = Desk();

        desk.Reported("first");

        Assert.That(_acceptedBetween, Is.Empty, "its checks have not agreed yet");

        _converged = true;
        desk.ChecksPassed("first");

        Assert.That(_acceptedBetween, Is.EqualTo(new[] { "lk-first" }));
    }

    [Test]
    public void AnAcceptedReport_StartsItsCardAgain_WhileItsObjectiveHasCriteriaLeft()
    {
        Desk().Confirmed(AcceptedByTheUser());

        Assert.That(_delivered, Is.EqualTo(new[]
        {
            ("first", "The user accepted your report. Objective 1.1 still has unticked criteria, and no other card is working on it: carry on from your handover."),
        }));
    }

    [Test]
    public void AnAcceptedReport_StartsNothing_WhileAnotherCardOfItsObjectiveRuns()
    {
        _running.Add("second");

        Desk().Confirmed(AcceptedByTheUser());

        Assert.That(_delivered, Is.Empty);
    }

    [Test]
    public void AnAcceptedReport_StartsNothing_WhenItsObjectiveHasNothingLeft()
    {
        _reading = Reading("- [x] One.\n  - Evidence: seen");
        _plan = Plan("- [x] One.\n  - Evidence: seen");

        Desk().Confirmed(AcceptedByTheUser());

        Assert.That(_delivered, Is.Empty);
    }

    [Test]
    public void AReportTheseusAcceptedBetweenSteps_StartsNothing()
    {
        Desk().Confirmed(AcceptedByTheUser() with { SatisfiedBy = LinkBook.AcceptedBetweenSteps });

        Assert.That(_delivered, Is.Empty, "the next step is another card's");
    }

    [Test]
    public void AnAcceptedVerifiersReport_StartsNothing()
    {
        _role = WorkstreamRole.Verifier;

        Desk().Confirmed(AcceptedByTheUser());

        Assert.That(_delivered, Is.Empty, "its job ends with its report");
    }

    [TestCase("Delivers: all of the brief")]
    [TestCase("# Report")]
    public void AnAcceptedReport_WhoseDeliversLineCannotBeRead_SaysSo(string report)
    {
        Link link = AcceptedWith(report);

        Desk().Confirmed(link);

        Assert.That(_notices.Single(), Does.Contain("First step's report was accepted, but its Delivers line cannot be read"));
        Assert.That(_notices.Single(), Does.Not.Contain("criteria ticked from the report"), "said once");
    }

    [Test]
    public void AnAcceptedReport_WhoseDocumentIsMissing_SaysSo()
    {
        Desk().Confirmed(AcceptedByTheUser());

        Assert.That(_notices.Single(), Does.Contain("its Delivers line cannot be read, so nothing was ticked"));
    }

    [Test]
    public void AnAcceptedReport_NamingACriterionThePlanDoesNotHave_SaysSo()
    {
        Link link = AcceptedWith("Delivers: 1.1.9");

        Desk().Confirmed(link);

        Assert.That(_notices.Single(), Does.Contain("project.md has no criterion 1.1.9"));
    }

    [Test]
    public void AnAcceptedReport_WhoseCriterionNowReadsOtherwise_SaysSo_AndTicksNothing()
    {
        Link link = Naming("Delivers: 1.1.1", "What it used to say.");

        Desk().Confirmed(link);

        Assert.That(_delivered.Single().Text, Does.Contain("these were left for the user to tick, and are not yours to do again: 1.1.1"));
        Assert.That(_plan, Does.Contain("- [ ] One."));
        Assert.That(_notices.Single(), Does.Contain("Not ticked, since they are not as they were when the report was filed: 1.1.1 (\"What it used to say.\") is not there any more as it was worded."));
    }

    [TestCase(true, "Accepting this report does not tick, since they are not as they were when it was filed: 1.1.1", TestName = "BeforeAccept_TheWindowNamesWhatWillNotBeTicked")]
    [TestCase(false, "ticks them by number alone", TestName = "BeforeAccept_TheWindowSaysTheReportGoesByNumber")]
    public void TheWindowWarns(bool isKept, string warning)
    {
        Link link = (isKept ? Naming("Delivers: 1.1.1", "What it used to say.") : AcceptedWith("Delivers: 1.1.1")) with { SatisfiedUtc = null, SatisfiedBy = null };
        _links = [link, Report("second") with { SatisfiedUtc = Nine }];
        ReportDesk desk = Desk();
        ReportWindowViewModel? window = null;
        desk.Show = shown => window = shown;

        desk.Open(link.Id);
        Assert.That(() => window!.IsLoaded, Is.True.After(10000, 10));

        Assert.That(window!.Report.IsDecidedHere, Is.True, window.Report.Gate);
        Assert.That(window.HasCriteriaWarning, Is.True);
        Assert.That(window.CriteriaWarning, Does.Contain(warning));
    }

    [TestCase(true, false, TestName = "AReportFiledWithItsWording_IsTickedWithoutAWarning")]
    [TestCase(false, true, TestName = "AReportFiledWithoutItsWording_SaysItWasTickedByNumber")]
    public void ByNumberAlone(bool isKept, bool isSaid)
    {
        Link link = isKept ? Naming("Delivers: 1.1.1", "One.") : AcceptedWith("Delivers: 1.1.1");

        Desk().Confirmed(link);

        Assert.That(_plan, Does.Contain("- [x] One."));
        Assert.That(_notices.Single().Contains("ticked by number alone", StringComparison.Ordinal), Is.EqualTo(isSaid));
    }

    private Link Naming(string report, string text)
    {
        Link link = AcceptedWith(report);

        return link with { LatestReport = link.LatestReport! with { Delivered = [new ReportedCriterion("1.1", 1, text, "Plan")] } };
    }

    [Test]
    public void AReportTheUserAccepts_TicksWhatItNames_ThoughAnotherStepHasNotReported()
    {
        Link link = AcceptedWith("# Report\n\n**Delivers:** 1.1.1");

        Desk().Confirmed(link);

        Assert.That(_plan, Does.Contain("- [x] One."));
    }

    [Test]
    public void AReportTheseusAcceptedBetweenSteps_TicksNothing()
    {
        Link link = AcceptedWith("Delivers: 1.1.1") with { SatisfiedBy = LinkBook.AcceptedBetweenSteps };

        Desk().Confirmed(link);

        Assert.That(_plan, Does.Contain("- [ ] One."), "only the user's acceptance ticks");
    }

    private Link AcceptedWith(string report)
    {
        string document = Path.Combine(_folder, "first-REPORT.md");
        File.WriteAllText(document, report);

        return AcceptedByTheUser() with { LatestReport = AcceptedByTheUser().LatestReport! with { Document = document } };
    }

    private static Link AcceptedByTheUser() => Report("first") with { SatisfiedUtc = Nine, SatisfiedBy = "board" };

    [Test]
    public void TheFinishedReport_IsLeftForTheUser()
    {
        _links = [Report("first") with { SatisfiedUtc = Nine }, Report("second")];
        ReportDesk desk = Desk();

        desk.Reported("second");

        Assert.That(_acceptedBetween, Is.Empty);
        Assert.That(desk.IsOwnersToAccept(_links[1]), Is.True);
    }

    [Test]
    public void SendingASpecBack_GivesTheCardTheReason_AndShowsItUntilTheCardReports()
    {
        ReportDesk desk = Desk();
        SpecAtGate spec = new("p", "first", "abcdef1234", "spec text", new WorkstreamSource(null));

        string told = desk.SendBackSpec(spec, "split criterion 2");

        Assert.That(told, Is.EqualTo("first is told with its next turn."));
        Assert.That(_delivered.Single().Text, Does.StartWith("The user sent your spec back: split criterion 2."));
        Assert.That(desk.SentBackLine("first"), Is.EqualTo("Sent back: split criterion 2"));

        desk.SpecAccepted("first");

        Assert.That(desk.SentBackLine("first"), Is.Null, "accepting the reworked spec answers it");
    }

    [Test]
    public void AReportSentBack_IsAnsweredByTheNextReport_NotByAcceptingASpec()
    {
        _links = [Report("first") with { SatisfiedUtc = Nine }, Report("second")];
        ReportDesk desk = Desk();
        ReportWindowViewModel? window = null;
        desk.Show = shown => window = shown;
        desk.Open("lk-second");

        window!.AskSendBackCommand.Execute(null);
        window.Reason = "redo the scenarios";
        window.SendBackCommand.Execute(null);
        desk.SpecAccepted("second");

        Assert.That(desk.SentBackLine("second"), Is.EqualTo("Sent back: redo the scenarios"));
        Assert.That(_delivered.Single().Card, Is.EqualTo("second"));

        desk.Reported("second");

        Assert.That(desk.SentBackLine("second"), Is.Null);
    }

    [Test]
    public void WhatIsSentBack_KeepsItsProjectAndStep_AfterTheCardAnswers()
    {
        _links = [Report("second")];
        ReportDesk desk = Desk();
        ReportWindowViewModel? window = null;
        desk.Show = shown => window = shown;
        desk.SendBackSpec(new SpecAtGate("p", "first", "abcdef1234", "spec text", new WorkstreamSource(null)), "split criterion 2");
        desk.Open("lk-second");
        window!.AskSendBackCommand.Execute(null);
        window.Reason = "redo the scenarios";
        window.SendBackCommand.Execute(null);

        desk.SpecAccepted("first");
        desk.Reported("second");

        Assert.That(desk.SpecsSentBack("first").Single().Reason, Is.EqualTo("split criterion 2"), "a spec has no link to keep it");
        Assert.That(desk.SpecsSentBack("second"), Is.Empty, "a report's reasons are kept with its link");
        Assert.That(desk.SentBackHistory().Select(sent => (sent.Project, sent.Step, sent.What, sent.Reason)), Is.EquivalentTo(new[]
        {
            ("p", "first", "spec", "split criterion 2"), ("p", "second", "report", "redo the scenarios"),
        }));
    }
}
