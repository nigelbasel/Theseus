using Theseus.Model.Projects;
using static Theseus.Tests.Projects.Checks.CheckPasses;

namespace Theseus.Tests.Projects.Checks;

/// <summary>A weakened test is a finding of its pass until it is restored or the reviewer accepts the builder's note.</summary>
[TestFixture]
public class WeakenedTestFindingsTests
{
    private static readonly TestWeakening Loosened = new("BasketTests.TotalIsFive", "an assertion was loosened", "tests/BasketTests.cs");

    private string _folder = null!;
    private StepCheckRecords _records = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("theseus-weakened-").FullName;
        _records = new StepCheckRecords(_folder);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void AWeakenedTest_StandsAsAFinding_ThoughTheReviewerFoundNothing()
    {
        CheckHistory history = Pass(Found(Loosened), Review());

        CheckFinding finding = history.Passes.Single().Review.Findings.Single();
        Assert.That((finding.Id, finding.Kind, finding.Text), Is.EqualTo(("1.T1", FindingKind.TestWeakened, Loosened.Text)));
        Assert.That(history.IsConverged, Is.False);
    }

    [Test]
    public void ANoteTheReviewerAccepts_SettlesIt_AndIsKeptInTheReview()
    {
        CheckHistory history = Pass(Found(Loosened), Review() with { AcceptedTestNotes = [new AcceptedTestNote(Loosened.Text, "The price rose.")] });

        Assert.That(history.IsConverged, Is.True);
        Assert.That(history.Passes.Single().Review.Comments, Does.Contain("The price rose."));
    }

    [Test]
    public void ANoteAcceptedOnce_IsNotAskedForAgain()
    {
        Pass(Found(Loosened), Review([Finding("1.1")]) with { AcceptedTestNotes = [new AcceptedTestNote(Loosened.Text, "The price rose.")] });

        Assert.That(Pass(Found(Loosened), Review(fixedIds: ["1.1"])).IsConverged, Is.True);
    }

    [Test]
    public void ATestPutBack_IsFixed_ThoughOtherFindingsAreNot()
    {
        Pass(Found(Loosened), Review());

        CheckHistory history = Pass(Found(), Review([Finding("2.1")]));

        Assert.That(history.Open.Select(finding => finding.Id), Is.EqualTo(new[] { "2.1" }));
    }

    [Test]
    public void AReviewerSayingItIsFixed_DoesNotSettleOneThatStillStands()
    {
        Pass(Found(Loosened), Review());

        CheckHistory history = Pass(Found(Loosened), Review(fixedIds: ["1.T1"]));

        Assert.That(history.Open.Select(finding => finding.Id), Does.Contain("1.T1").And.Contain("2.T1"));
        Assert.That(history.IsConverged, Is.False);
    }

    [Test]
    public void AComparisonThatCouldNotBeMade_IsSaidInTheReview_AndSettlesNothingFoundBefore()
    {
        Pass(Found(Loosened), Review());

        CheckHistory history = Pass(new TestComparison("git could not compare it"), Review());

        Assert.That(history.IsConverged, Is.False);
        Assert.That(history.Passes[^1].Review.Comments, Does.StartWith("Theseus did not check whether tests were weakened in the whole change: git could not compare it."));
    }

    [TestCase(true, true)]
    [TestCase(false, false)]
    public void OnceTheWorkHasLanded_TheReviewerSettlesATestPutBackSince_WithItsCommit(bool wasCheckedOnThePrimary, bool isSettled)
    {
        Pass(Found(Loosened), Review());

        CheckHistory history = Pass(new TestComparison("its work is in main already"),
            Review() with { IsRechecked = wasCheckedOnThePrimary, FixedSince = [new FixedSince("2.T1", "def5678")] });

        Assert.That(history.Open.Count == 0, Is.EqualTo(isSettled));
        Assert.That(history.Passes[^1].Review.FixedSince.Single().What, Is.EqualTo(isSettled ? Loosened.Text : "2.T1"));
    }

    [Test]
    public void WhatTheseusJustCompared_IsNotSettledByTheReviewerSayingItWasFixedSince()
    {
        CheckHistory history = Pass(Found(Loosened), Review() with { IsRechecked = true, FixedSince = [new FixedSince("1.T1", "def5678")] });

        Assert.That(history.Open.Single().Id, Is.EqualTo("1.T1"));
    }

    [Test]
    public void APassRecordedBeforeTestsWereCompared_StillReads()
    {
        File.WriteAllText(Path.Combine(_folder, StepCheckRecords.PassesFile),
            """{"pass":1,"review":{"card":"r","commit":"abc","findings":[],"fixed":[],"comments":"Good.","atUtc":"2026-12-04T09:00:00+00:00"},"tests":{"card":"t","commit":"abc","run":1,"failed":0,"failures":"","scenarios":[],"atUtc":"2026-12-04T09:00:00+00:00"}}""" + "\n");

        Assert.That(new StepCheckRecords(_folder).Read().Passes.Single().Review.AcceptedTestNotes, Is.Empty);
    }

    private static TestComparison Found(params TestWeakening[] weakenings) => new(weakenings, [], []);

    private CheckHistory Pass(TestComparison compared, ReviewHalf review)
    {
        _records.Begin();
        _records.Compared(compared);
        _records.Review(review);
        _records.Tests(TestRun());
        _records.Told();

        return _records.Read();
    }
}
