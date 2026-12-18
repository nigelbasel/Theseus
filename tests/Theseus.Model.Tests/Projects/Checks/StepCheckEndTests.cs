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

    private CheckHistory Finish(IReadOnlyList<CheckFinding> findings, TestsHalf tests)
    {
        StepCheckRecords records = new StepCheckRecords(_folder);
        records.Begin();
        records.Review(Review(findings));
        records.Tests(tests);

        return new StepCheckEnd(_cards, folder => new StepCheckRecords(folder)).Run(Step);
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
            Assert.That(_cards.Told[0].Text, Does.Contain("leave this one").And.Contain("fails on the primary too, not this step's"));
            Assert.That(_cards.Told[1].Text, Does.Contain("Review and tests passed on pass 2"));
            (string builder, string text) = _cards.ToldLead.Single();
            Assert.That(builder, Is.EqualTo("builder"));
            Assert.That(text, Does.Contain("897f5be8")
                .And.Contain("- DocsDiagramsTests.EveryDiagramInTheDocs_Draws: Edge finished without drawing the diagrams."));
        });
    }

    [Test]
    public void TheFifthPassWithoutSettling_PausesTheStep_NamingWhatItCannotGetPast()
    {
        for (int pass = 1; pass <= 5; pass++)
        {
            Finish([Finding($"{pass}.1", text: "Name the class for what it does.")]);
        }

        Assert.That(_cards.Paused.Single(), Is.EqualTo(("builder", "Review and tests did not converge after 5 passes: Name the class for what it does.")));
        Assert.That(_cards.Told[^1].Start, Is.False);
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
