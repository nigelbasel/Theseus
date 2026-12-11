using Theseus.Model.Projects;
using static Theseus.Tests.Projects.Checks.CheckPasses;
using static Theseus.Tests.Projects.Checks.MeasuredPieces;

namespace Theseus.Tests.Projects.Checks;

/// <summary>How well the factory works on a project, from its steps' passes and what the user sent back.</summary>
[TestFixture]
public class ProjectMeasuresTests
{
    private static readonly DateTimeOffset Friday = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);

    private static ProjectMeasures Measure(IReadOnlyList<PieceOfWork> pieces, params SentBack[] sentBack) =>
        new("theseus", pieces, sentBack, TimeZoneInfo.Utc);

    private static SentBack Sent(string card, DateTimeOffset at, string? project = null, string? step = null) =>
        new(card, "report", "no diagrams", at, project, step);

    [Test]
    public void AStepCameRight_AtItsFirstPassWithNothingToFixAndNothingFailing()
    {
        ProjectMeasures measures = Measure([Piece("build", "b", Pass(1, [Finding("1.1")]), Pass(2, failed: 2), Pass(3), Pass(4))]);

        Assert.That(measures.Steps.Single().CameRight?.Pass, Is.EqualTo(3));
        Assert.That((measures.CameRight, measures.AveragePasses), Is.EqualTo((1, 3.0)));
    }

    [Test]
    public void AStepWithNoCleanPass_HasNotComeRight_AndIsLeftOutOfTheAverage()
    {
        ProjectMeasures measures = Measure([Piece("build", "b", Pass(1, failed: 1)), Piece("other", "o", Pass(1), Pass(2))]);

        Assert.That(measures.Steps[0].CameRight, Is.Null);
        Assert.That((measures.CameRight, measures.AveragePasses), Is.EqualTo((1, 1.0)));
    }

    [Test]
    public void FindingsAreCountedByKind_TheMostFrequentFirst()
    {
        ProjectMeasures measures = Measure([Piece("build", "b",
            Pass(1, [Finding("1.1"), Finding("1.2", FindingKind.Tests), Finding("1.3", FindingKind.Tests)]), Pass(2, [Finding("2.1", FindingKind.ClassSize)]))]);

        Assert.That(measures.Steps.Single().Findings.Words, Is.EqualTo("4: tests 2, naming 1, class size 1"));
        Assert.That(measures.Findings.Total, Is.EqualTo(4));
    }

    [Test]
    public void AFailingHiddenScenario_IsAFailureOfItsPass_AsAFailingTestIs()
    {
        ProjectMeasures measures = Measure([Piece("build", "b", Pass(1, failed: 2, scenarios: [new ScenarioVerdict("login", false, "blank")]), Pass(2))]);

        Assert.That(measures.Steps.Single().Passes.Select(pass => pass.Failures), Is.EqualTo(new[] { 3, 0 }));
        Assert.That(measures.Failures, Is.EqualTo(3));
    }

    [Test]
    public void ASendBack_CountsForTheStepItNames_EvenOnceItsCardHasMovedOn()
    {
        PieceOfWork first = Piece("first", "b") with { IsCurrentPiece = false };
        ProjectMeasures measures = Measure([first, Piece("second", "b", Pass(1))], Sent("b", Friday, "theseus", "first"));

        Assert.That(measures.Steps.Select(step => (step.Step, step.SentBack.Count)), Is.EqualTo(new[] { ("The first step", 1), ("The second step", 0) }));
    }

    [Test]
    public void ASendBackNamingNoStep_CountsForItsCardsCurrentPiece()
    {
        PieceOfWork first = Piece("first", "b", Pass(1)) with { IsCurrentPiece = false };
        ProjectMeasures measures = Measure([first, Piece("second", "b", Pass(1))], Sent("B", Friday));

        Assert.That(measures.Steps.Select(step => step.SentBack.Count), Is.EqualTo(new[] { 0, 1 }));
    }

    [Test]
    public void ASendBackInAnotherProject_IsNotCounted()
    {
        Assert.That(Measure([Piece("build", "b", Pass(1))], Sent("b", Friday, "another", "build")).SentBack, Is.Zero);
    }

    [Test]
    public void AStepNeitherCheckedNorSentBack_IsLeftOut_AndCountedAsSuch()
    {
        ProjectMeasures measures = Measure([Piece("build", "b", Pass(1)), Piece("later", "l")]);

        Assert.That(measures.Steps.Select(step => step.Step), Is.EqualTo(new[] { "The build step" }));
        Assert.That(measures.LeftOut, Is.EqualTo(1));
    }

    [Test]
    public void WeeksStartOnMonday_LatestFirst_EachWithItsOwnFigures()
    {
        DateTimeOffset sunday = new(2026, 12, 6, 23, 0, 0, TimeSpan.Zero);
        DateTimeOffset monday = new(2026, 12, 7, 1, 0, 0, TimeSpan.Zero);
        ProjectMeasures measures = Measure(
            [Piece("build", "b", Pass(1, [Finding("1.1")], failed: 2).At(sunday), Pass(2).At(monday))], Sent("b", monday, "theseus", "build"));

        Assert.That(measures.Weeks, Is.EqualTo(new[]
        {
            new WeekMeasures(new DateOnly(2026, 12, 7), 1, 2.0, 0, 0, 1),
            new WeekMeasures(new DateOnly(2026, 11, 30), 0, null, 1, 2, 0),
        }));
    }

    [Test]
    public void AWeek_IsTheUsersOwn_NotUtcs()
    {
        DateTimeOffset lateOnSunday = new(2026, 12, 6, 23, 0, 0, TimeSpan.Zero);
        TimeZoneInfo twoAhead = TimeZoneInfo.CreateCustomTimeZone("two", TimeSpan.FromHours(2), "two", "two");

        ProjectMeasures measures = new("theseus", [Piece("build", "b", Pass(1).At(lateOnSunday))], [], twoAhead);

        Assert.That(measures.Weeks.Single().Monday, Is.EqualTo(new DateOnly(2026, 12, 7)));
    }

    [Test]
    public void APass_FinishedWhenItsLaterHalfWasIn()
    {
        CheckPass pass = Pass(1);

        Assert.That((pass with { Tests = pass.Tests with { AtUtc = Friday.AddHours(3) } }).FinishedUtc, Is.EqualTo(Friday.AddHours(3)));
    }
}
