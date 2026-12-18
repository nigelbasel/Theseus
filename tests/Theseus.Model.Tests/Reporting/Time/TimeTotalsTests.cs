using Theseus.Model.Attention;
using Theseus.Model.Projects;
using Theseus.Model.Reporting.Time;
using static Theseus.Tests.Reporting.Time.TimeFixtures;

namespace Theseus.Tests.Reporting.Time;

[TestFixture]
public sealed class TimeTotalsTests
{
    private static readonly IReadOnlyList<PieceIdEntry> Pieces =
        [new("p1", "atlas", "cache-spike", ["cache"]), new("p2", "atlas", "auth-research", ["auth"]), new("p3", "zephyr", "other", ["else"])];

    [Test]
    public void TheCardsFigures_AddUpToTheTimeWindowsTotal_ForTheSameRange()
    {
        TimeData everything = Data(Facts([.. Day1(), .. Lines()], [Start("cache", "ABC-1", At(9, 10)), Stop("cache", At(9, 20))],
            [new LockWait("cache", "s1", "tests", At(10), At(10, 30))]));
        TimeQuery window = Today([TimeDimension.Card], [TimeMeasure.Attended, TimeMeasure.Machine]);
        TimeData sameRange = everything with { Facts = [.. everything.Facts.Where(window.Filter.Passes)] };
        TimeTotals totals = new(sameRange, Pieces);
        TimeTable table = window.Run(everything);

        List<TimeSpent> cards = [.. sameRange.Facts.Select(fact => fact.Card).Distinct().Select(totals.ForCard)];

        Assert.Multiple(() =>
        {
            Assert.That(cards.Sum(card => card.AttendedHours), Is.EqualTo(table.Total[TimeMeasure.Attended].Value).Within(1e-9));
            Assert.That(cards.Sum(card => card.MachineHours), Is.EqualTo(table.Total[TimeMeasure.Machine].Value).Within(1e-9));
            Assert.That(table.Total[TimeMeasure.Machine].Value, Is.GreaterThan(0));
            Assert.That(table.Total[TimeMeasure.Attended].Value, Is.GreaterThan(0));
        });
    }

    [Test]
    public void EachCardsFigure_IsItsRowOfTheTimeWindow()
    {
        TimeData data = Data(Facts(Lines()));
        TimeTotals totals = new(data, Pieces);
        TimeTable table = Today([TimeDimension.Card]).Run(data);

        Assert.That(table.Rows.Select(row => (row[TimeMeasure.Attended].Value, row[TimeMeasure.Machine].Value)),
            Is.EqualTo(table.Rows.Select(row => totals.ForCard(row.Facts[0].Card)).Select(spent => ((double?)spent.AttendedHours, (double?)spent.MachineHours))));
    }

    [Test]
    public void AProjectsFigure_IsItsRowOfTheTimeWindow()
    {
        TimeData data = Data(Facts(Lines()));
        TimeRow atlas = Today([TimeDimension.Project]).Run(data).Rows.Single(row => row.Label == "atlas");
        TimeSpent project = new TimeTotals(data, Pieces).ForProject("atlas");

        Assert.That((project.AttendedHours, project.MachineHours),
            Is.EqualTo((atlas[TimeMeasure.Attended].Value, atlas[TimeMeasure.Machine].Value)).Within(1e-9));
    }

    [Test]
    public void APiecesTime_IsWhatWasStampedWithItsId_WhicheverCardSpentIt()
    {
        TimeTotals totals = new(Data(Facts(
        [
            Machine("cache", At(9), At(10)) with { PieceId = "p1" },
            Machine("tidy", At(11), At(12)) with { PieceId = "p1" },
        ])), Pieces);

        Assert.That(totals.ForPiece("ATLAS", "Cache-Spike").MachineHours, Is.EqualTo(2));
    }

    [Test]
    public void TheListedPieces_AndWhatIsOnNoneOfThem_AddUpToTheProject()
    {
        TimeTotals totals = new(Data(Facts(Lines())), Pieces);

        TimeSpent sum = totals.ForPiece("atlas", "cache-spike").Plus(totals.NotOnAnyOf("atlas", ["cache-spike"]));

        Assert.That(sum, Is.EqualTo(totals.ForProject("atlas")));
    }

    [Test]
    public void TimeOnAnotherProjectsPiece_IsOnNoPieceOfThisProject()
    {
        TimeTotals totals = new(Data(Facts([Machine("cache", At(9), At(10)) with { PieceId = "p3" }])), Pieces);

        Assert.That(totals.NotOnAnyOf("atlas", ["other"]).MachineHours, Is.EqualTo(1));
    }

    [Test]
    public void ACardWhoseTimeTouchesTheUnmeasuredWeeks_SaysItsAttendedTimeIsPartlyMeasured()
    {
        TimeData data = Data(Facts(Lines())) with { Breaks = [] };

        Assert.That(new TimeTotals(data, Pieces).ForCard("cache").AttendedIsPartlyMeasured, Is.True);
    }

    [Test]
    public void ACardWithNoTime_HasNone() => Assert.That(TimeTotals.None.ForCard("cache"), Is.EqualTo(TimeSpent.None));

    [Test]
    public void AProjectWithNoTime_HasNone() => Assert.That(TimeTotals.None.ForProject("atlas"), Is.EqualTo(TimeSpent.None));

    [Test]
    public void TwoPiecesGivenOneId_DoNotStopTheFigures()
    {
        TimeTotals totals = new(Data(Facts(Lines())), [.. Pieces, new PieceIdEntry("p1", "atlas", "copy", [])]);

        Assert.That(totals.ForCard("cache").MachineHours, Is.EqualTo(2));
    }

    private static IReadOnlyList<AttentionInterval> Day1() =>
        [Machine("auth", At(9).AddDays(-1), At(11).AddDays(-1)), Attended("auth", At(9).AddDays(-1), At(10).AddDays(-1))];

    private static IReadOnlyList<AttentionInterval> Lines() =>
    [
        Machine("cache", At(9), At(11)) with { PieceId = "p1" },
        Machine("auth", At(9, 30), At(10), "s2") with { PieceId = "p2" },
        Machine("tidy", At(13), At(14), "s3", project: null),
        Attended("cache", At(9), At(9, 45)) with { PieceId = "p1" },
        Attended("project: atlas", At(12), At(12, 15)),
        Attended("unmatched: notes", At(15), At(15, 6), project: null),
    ];
}
