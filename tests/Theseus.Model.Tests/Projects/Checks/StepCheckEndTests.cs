using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Projects.UseCases;
using static Theseus.Tests.Projects.Checks.CheckPasses;

namespace Theseus.Tests.Projects.Checks;

/// <summary>When a pass is in, the step is told to finish or what to fix, and paused after five passes that do not settle.</summary>
[TestFixture]
public class StepCheckEndTests
{
    private string _folder = null!;
    private FakeCheckCards _cards = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("theseus-step-check-end-").FullName;
        _cards = new FakeCheckCards();
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    private CheckStepFacts Step => new("builder", "Build the login", "login", _folder, "nigel/theseus", string.Empty, DateTimeOffset.UnixEpoch);

    private CheckHistory Finish(IReadOnlyList<CheckFinding> findings, int failed = 0) => Finish(findings, TestRun(failed: failed));

    private CheckHistory Finish(IReadOnlyList<CheckFinding> findings, TestsHalf tests, FinishedStep? finished = null)
    {
        StepCheckRecords records = new StepCheckRecords(_folder);
        records.Begin();
        records.Review(Review(findings));
        records.Tests(tests);

        return new StepCheckEnd(_cards, folder => new StepCheckRecords(folder)).Run(Step, finished);
    }

    [Test]
    public void ACleanPass_TellsTheStepToFinish_AndStartsItIfItStopped()
    {
        Finish([]);

        (string card, string text, bool start) = _cards.Told.Single();
        Assert.That(card, Is.EqualTo("builder"));
        Assert.That(text, Does.Contain("Review and tests passed on pass 1").And.Contain("report_back"));
        Assert.That(start, Is.True);
        Assert.That(_cards.Paused, Is.Empty);
    }

    [Test]
    public void APassWithFindings_TellsTheStepEachFinding_AndToAskForTheNextPass()
    {
        Finish([Finding("1.1", FindingKind.ClassSize, "Split ShellViewModel.")], failed: 2);

        string text = _cards.Told.Single().Text;
        Assert.That(text, Does.Contain("- 1.1 (ClassSize): Split ShellViewModel."));
        Assert.That(text, Does.Contain("- 2 of 410 tests failed"));
        Assert.That(text, Does.Contain("now_at(\"review\", ...) for pass 2"));
    }

    [Test]
    public void ATestThatFailsOnTheBaseCommitToo_IsNotCounted_AndTheStepSettles_AndTheLeadIsToldOnce()
    {
        TestsHalf onBase = TestRun() with
        {
            BaseCommit = "897f5be8",
            FailingOnBase = [new BaseFailure("DocsDiagramsTests.EveryDiagramInTheDocs_Draws", "Edge finished without drawing the diagrams.")],
        };

        Finish([Finding("1.1")], onBase);
        CheckHistory settled = Finish([], onBase);

        Assert.Multiple(() =>
        {
            Assert.That(settled.IsConverged, Is.True);
            Assert.That(settled.Summary, Does.EndWith("0 failed, 1 failing on the primary too"));
            Assert.That(_cards.Told[0].Text, Does.Contain("not counted").And.Contain("fails on the primary too, not this step's"));
            Assert.That(_cards.Told[1].Text, Does.Contain("Review and tests passed on pass 2"));
            (string builder, string text) = _cards.ToldLead.Single();
            Assert.That(builder, Is.EqualTo("builder"));
            Assert.That(text, Does.Contain("897f5be8")
                .And.Contain("- DocsDiagramsTests.EveryDiagramInTheDocs_Draws: Edge finished without drawing the diagrams."));
        });
    }

    [Test]
    public void AProjectDefect_WithNoLeadToTell_IsGivenToTheBuilder_ForTheUser()
    {
        _cards.HasLead = false;

        Finish([], TestRun() with { BaseCommit = "897f5be8", FailingOnBase = [new BaseFailure("DocsDiagramsTests", "Edge drew nothing.")] });

        Assert.That(_cards.Told[0].Text, Does.StartWith("This project has no lead to tell, so tell the user:").And.Contain("DocsDiagramsTests"));
    }

    private static FinishedStep Landed => new("its work has landed in nigel/theseus", true);

    private static FinishedStep Reported => new("it has reported back", false);

    [Test]
    public void WhatAPassFinds_OnceTheWorkHasLanded_GoesToTheLead_AndTheChecksAreClosed()
    {
        CheckHistory history = Finish([Finding("1.1", text: "Name the class for what it does.")], TestRun(), Landed);

        Assert.Multiple(() =>
        {
            Assert.That(_cards.ToldLead.Single().Text, Does.StartWith("A defect for the project").And.Contain("Name the class for what it does."));
            Assert.That(_cards.Told.Single().Start, Is.False);
            Assert.That(_cards.Paused, Is.Empty);
            Assert.That(history.ClosedBecause, Is.EqualTo(Landed.Why));
            Assert.That(history.Unsettled, Is.EqualTo("Its review and tests were not settled. Last found: Name the class for what it does."));
            Assert.That(history.IsConverged, Is.False);
        });
    }

    [Test]
    public void WhatIsFixedSince_IsNotToldToTheLead_ButWhatStillHoldsIs()
    {
        StepCheckRecords records = new(_folder);
        records.Begin();
        records.Review(Review([Finding("1.1", FindingKind.Correctness, "A resuming card is not asked.")]) with
        {
            PrimaryCommit = "4f327093",
            IsRechecked = true,
            FixedSince = [new FixedSince("NextTurnTells shortens an expiry.", "a9d3c6eb")],
        });
        records.Tests(TestRun() with
        {
            PrimaryCommit = "4f327093",
            IsRechecked = true,
            FixedSince = [new FixedSince("CorruptThenSaveTests.TheLockResourceTable_IsNotSavedOver", "a9d3c6eb")],
        });

        new StepCheckEnd(_cards, folder => new StepCheckRecords(folder)).Run(Step, new FinishedStep("its work has landed in nigel/theseus", true));

        string told = string.Join(Environment.NewLine, _cards.ToldLead.Select(each => each.Text));
        Assert.Multiple(() =>
        {
            Assert.That(told, Does.Contain("A resuming card is not asked."));
            Assert.That(told, Does.Not.Contain("NextTurnTells").And.Not.Contain("CorruptThenSaveTests").And.Not.Contain("not checked again on the primary"));
        });
    }

    [TestCase(true, true, false)]
    [TestCase(true, false, true)]
    [TestCase(false, true, true)]
    public void ACleanPass_StartsTheCard_UnlessItHasLandedAndReported(bool hasLanded, bool hasReported, bool isStarted)
    {
        FinishedStep landed = new("its work is over", hasLanded) { ReportedUtc = hasReported ? DateTimeOffset.UnixEpoch : null };

        Finish([], TestRun(), landed);

        Assert.That(_cards.Told.Single().Start, Is.EqualTo(isStarted));
    }

    [Test]
    public void WhatWasFoundBeforeItLanded_IsToldToTheLead_AsNotCheckedAgain()
    {
        Finish([Finding("1.1")], TestRun(), new FinishedStep("its work has landed in nigel/theseus", true));

        Assert.That(_cards.ToldLead.Single().Text, Does.Contain("not checked again on the primary"));
    }

    [Test]
    public void ACleanPass_OnceTheWorkHasLanded_SettlesAsAnyOther()
    {
        CheckHistory history = Finish([], TestRun(), Landed);

        Assert.That((history.IsConverged, history.ClosedBecause), Is.EqualTo((true, (string?)null)));
        Assert.That(_cards.ToldLead, Is.Empty);
    }

    [Test]
    public void AStepThatReportedBack_IsNotPausedByItsFifthPass_AndItsChecksAreClosed()
    {
        for (int pass = 1; pass <= 4; pass++)
        {
            Finish([Finding($"{pass}.1")]);
        }

        CheckHistory history = Finish([Finding("5.1")], TestRun(), Reported);

        Assert.Multiple(() =>
        {
            Assert.That(_cards.Paused, Is.Empty);
            Assert.That(history.HasGivenUp, Is.False);
            Assert.That(history.ClosedBecause, Is.EqualTo("it has reported back"));
        });
    }

    [TestCase(true, false)]
    [TestCase(false, true)]
    public void AnOpenPass_OfAStepWhoseWorkIsOver_IsClosedOnlyOnceNothingRunsIt(bool isBeingChecked, bool isClosed)
    {
        StepCheckRecords records = new StepCheckRecords(_folder);
        records.Begin();

        bool closed = new StepCheckEnd(_cards, _ => records).CloseIfIdle(Step, Landed, role => isBeingChecked && role == WorkstreamRole.Tester);

        Assert.That((closed, records.Read().IsUnderway), Is.EqualTo((isClosed, !isClosed)));
    }

    [Test]
    public void AStepThatGaveUp_AndThenLanded_IsClosed_AndTheLeadIsToldWhatWasLastFound()
    {
        for (int pass = 1; pass <= 5; pass++)
        {
            Finish([Finding($"{pass}.1", text: "Name the class for what it does.")]);
        }

        _cards.ToldLead.Clear();
        new StepCheckEnd(_cards, folder => new StepCheckRecords(folder)).CloseIfIdle(Step, Landed, _ => false);

        Assert.That(_cards.ToldLead.Single().Text, Does.Contain("has landed").And.Contain("5.1").And.Contain("Name the class for what it does."));
        Assert.That(_cards.PausesLifted, Is.EqualTo(new[] { "builder" }));
    }

    private static Func<WorkstreamRole, bool> NothingRuns => _ => false;

    [Test]
    public void WhatAHalfFound_InLandedWork_ReachesTheLeadAndTheOwner_WhenItsPassIsClosed()
    {
        StepCheckRecords records = new StepCheckRecords(_folder);
        records.Begin();
        records.Review(new ReviewHalf("r", "abc", [Finding("1.1", text: "Name the class for what it does.")], [], string.Empty, DateTimeOffset.UnixEpoch));

        new StepCheckEnd(_cards, _ => records).CloseIfIdle(Step, Landed, NothingRuns);

        Assert.That(_cards.ToldLead.Single().Text, Does.Contain("Name the class for what it does."));
        Assert.That(records.Read().Unsettled, Is.EqualTo("Its review and tests were not settled. Last found: Name the class for what it does."));
    }

    [Test]
    public void APassWhoseMissingHalfIsDead_IsClosed_ThoughTheCardThatReportedStillRuns()
    {
        StepCheckRecords records = new StepCheckRecords(_folder);
        records.Begin();
        records.Review(new ReviewHalf("r", "abc", [], [], string.Empty, DateTimeOffset.UnixEpoch));

        Assert.That(new StepCheckEnd(_cards, _ => records).CloseIfIdle(Step, Landed, role => role == WorkstreamRole.Reviewer), Is.True);
    }

    [TestCase(1, true)]
    [TestCase(-1, false)]
    public void AStepReported_WithThePassBeforeItUnsettled_IsClosed_ButOneSentBackToFixIsNot(int hoursAfterThePass, bool isClosed)
    {
        CheckHistory history = Finish([Finding("1.1")]);
        FinishedStep reported = Reported with { ReportedUtc = history.Passes[^1].FinishedUtc.AddHours(hoursAfterThePass) };

        Assert.That(new StepCheckEnd(_cards, folder => new StepCheckRecords(folder)).CloseIfIdle(Step, reported, role => role == WorkstreamRole.None), Is.EqualTo(isClosed));
    }

    [Test]
    public void ACardThatLandedAPart_AndGoesOn_IsGivenWhatWasFound_AndItsChecksStayOpen()
    {
        CheckHistory history = Finish([Finding("1.1")], TestRun(), Landed with { GoesOn = true });

        Assert.Multiple(() =>
        {
            Assert.That(_cards.Told.Single().Text, Does.Contain("Fix each"));
            Assert.That(_cards.ToldLead, Is.Empty);
            Assert.That(history.ClosedBecause, Is.Null);
        });
    }

    [Test]
    public void ACardThatGoesOn_IsGivenWhatWasFound_HoweverManyPassesItHasHad()
    {
        for (int pass = 1; pass <= 5; pass++)
        {
            Finish([Finding($"{pass}.1")]);
        }

        _cards.Told.Clear();
        _cards.ToldLead.Clear();
        CheckHistory history = Finish([Finding("6.1")], TestRun(), Landed with { GoesOn = true });

        Assert.Multiple(() =>
        {
            Assert.That(_cards.Told.Single().Text, Does.Contain("Fix each"));
            Assert.That(_cards.ToldLead, Is.Empty);
            Assert.That((history.HasGivenUp, history.ClosedBecause), Is.EqualTo((false, (string?)null)));
        });
    }

    [Test]
    public void ACardThatGoesOn_IsToldItsStalledPassWasClosed_AndWhatItsHalfFound()
    {
        StepCheckRecords records = new StepCheckRecords(_folder);
        records.Begin();
        records.Review(new ReviewHalf("r", "abc", [Finding("1.1", text: "Name the class for what it does.")], [], string.Empty, DateTimeOffset.UnixEpoch));

        new StepCheckEnd(_cards, _ => records).CloseIfIdle(Step, Landed with { GoesOn = true }, NothingRuns);

        Assert.That(_cards.Told.Single().Text, Does.Contain("Name the class for what it does.").And.Contain("was closed").And.Contain("now_at"));
        Assert.That(_cards.ToldLead, Is.Empty);
    }

    [Test]
    public void ATestThatFailsOnTheBase_InAPassThatIsClosed_StillReachesTheLead()
    {
        StepCheckRecords records = new StepCheckRecords(_folder);
        records.Begin();
        records.Tests(TestRun() with { BaseCommit = "897f5be8", FailingOnBase = [new BaseFailure("DocsDiagramsTests", "Edge drew nothing.")] });

        new StepCheckEnd(_cards, _ => records).CloseIfIdle(Step, Reported, NothingRuns);

        Assert.That(_cards.ToldLead.Single().Text, Does.Contain("DocsDiagramsTests: Edge drew nothing."));
    }

    [TestCase(true, 60, false)]
    [TestCase(false, 1, false)]
    [TestCase(false, 60, true)]
    public void AStepSentBack_IsClosed_OnlyWhenItsBuilderNeverStartsOnIt(bool isBuilding, int minutesSince, bool isClosed)
    {
        CheckHistory history = Finish([Finding("1.1")]);
        CheckStepFacts step = Step with { Now = history.Passes[^1].FinishedUtc.AddMinutes(minutesSince) };
        FinishedStep reported = Reported with { ReportedUtc = history.Passes[^1].FinishedUtc.AddMinutes(-1) };

        Assert.That(new StepCheckEnd(_cards, folder => new StepCheckRecords(folder))
            .CloseIfIdle(step, reported, role => isBuilding && role == WorkstreamRole.None), Is.EqualTo(isClosed));
    }

    [TestCase(1, false, false)]
    [TestCase(6, true, true)]
    [TestCase(1, true, false)]
    public void AResultThatCouldNotBeTold_IsKept_AndToldNextTime(int passes, bool hasLanded, bool goesOn)
    {
        for (int pass = 1; pass < passes; pass++)
        {
            Finish([Finding($"{pass}.1")]);
        }

        _cards.Told.Clear();
        _cards.CannotTell = new InvalidOperationException("The session would not start.");
        FinishedStep? finished = hasLanded ? Landed with { GoesOn = goesOn } : null;

        Assert.Throws<InvalidOperationException>(() => Finish([Finding("9.1", text: "Name the class for what it does.")], TestRun(), finished));
        Assert.That(new StepCheckRecords(_folder).Read().IsUntold, Is.True);

        CheckHistory history = new StepCheckEnd(_cards, folder => new StepCheckRecords(folder)).Run(Step, finished);

        Assert.That(_cards.Told.Single().Text, Does.Contain("Name the class for what it does."));
        Assert.That(history.IsUntold, Is.False);
    }

    [Test]
    public void LettingItRunOn_OrClearing_KeepsAResultNobodyHasBeenTold()
    {
        StepCheckRecords records = new StepCheckRecords(_folder);
        records.Begin();
        records.Review(Review([Finding("1.1")]));
        records.Tests(TestRun());

        records.LetRunOn();
        records.Clear();

        Assert.That(records.Read().IsUntold, Is.True);
    }

    [Test]
    public void APassThatEnds_AfterItsChecksWereClosed_TellsNobodyAgain()
    {
        StepCheckRecords records = new StepCheckRecords(_folder);
        Finish([Finding("1.1")]);
        _cards.Told.Clear();
        records.Close("its work has landed in nigel/theseus");

        new StepCheckEnd(_cards, _ => records).Run(Step);

        Assert.That(_cards.Told, Is.Empty);
    }

    [Test]
    public void ACleanPass_ThenOneClosed_IsNotConverged()
    {
        StepCheckRecords records = new StepCheckRecords(_folder);
        Finish([], TestRun());
        records.Begin();
        records.Close("it has reported back");

        Assert.That(records.Read().IsConverged, Is.False);
    }

    [Test]
    public void ClosedChecks_OpenAgainWithTheNextPass()
    {
        StepCheckRecords records = new StepCheckRecords(_folder);
        records.Begin();
        records.Close("it has reported back");

        Assert.That(records.Begin().Current?.Pass, Is.EqualTo(1));
        Assert.That(records.Read().ClosedBecause, Is.Null);
    }

    [Test]
    public void TheFifthPassWithoutSettling_PausesTheStep_NamingWhatItCannotGetPast()
    {
        for (int pass = 1; pass <= 5; pass++)
        {
            Finish([Finding($"{pass}.1", text: "Name the class for what it does.")]);
        }

        Assert.That(_cards.Paused.Single(), Is.EqualTo(("builder", "Review and tests did not settle after 5 passes: Name the class for what it does.")));
        Assert.That(_cards.Told[^1].Start, Is.False);
        Assert.That(_cards.Told[^1].Text, Does.Contain("When you next run").And.Contain("now_at(\"review\", ...) for pass 6"), "however its pause ends, it knows what to do");
    }

    [Test]
    public void LetItRunAgain_NoLongerCountsTheStepAsGivenUp_StartsNoPass_AndAnUnsettledNextPassPausesItAgain()
    {
        for (int pass = 1; pass <= 5; pass++)
        {
            Finish([Finding($"{pass}.1", text: "Name the class for what it does.")]);
        }

        StepCheckRecords records = new StepCheckRecords(_folder);
        Assert.That(records.Read().HasGivenUp, Is.True);

        records.LetRunOn();

        Assert.Multiple(() =>
        {
            Assert.That(records.Read().HasGivenUp, Is.False, "the wait does not come back while the builder fixes");
            Assert.That(records.Read().IsUnderway, Is.False, "the next pass waits for the builder to ask for it");
        });

        Finish([Finding("6.1", text: "Name the class for what it does.")]);

        Assert.Multiple(() =>
        {
            Assert.That(records.Read().HasGivenUp, Is.True, "a sixth pass that does not settle gives up again");
            Assert.That(_cards.Paused, Has.Count.EqualTo(2));
        });
    }

    [Test]
    public void LetItRunAgain_WhileAPassIsUnderWay_ChangesNothing()
    {
        StepCheckRecords records = new StepCheckRecords(_folder);
        records.Begin();

        records.LetRunOn();

        Assert.That(records.Read().Current?.Pass, Is.EqualTo(1));
    }
}
