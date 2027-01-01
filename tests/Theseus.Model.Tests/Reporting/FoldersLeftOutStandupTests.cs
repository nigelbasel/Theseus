using Theseus.Model.Domain;
using Theseus.Model.Launching;
using Theseus.Model.Reporting;

namespace Theseus.Tests.Reporting;

/// <summary>The standup's line for a start that left out a folder: a drive path's colon does not cut it short.</summary>
[TestFixture]
public class FoldersLeftOutStandupTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 31, 18, 0, 0, TimeSpan.Zero);
    private static readonly StandupDay Span = StandupDay.For(new DateOnly(2026, 12, 31), Now, TimeZoneInfo.Utc);

    [Test]
    public void AStartWithoutAFolderOnADrive_IsSaidWhole_WithoutItsPath()
    {
        StandupCard card = new("fix", "A fix", "bugs", ["ABC-1"]);
        StandupProjectFacts bugs = new("bugs", "Fixing Bugs", [new StandupObjective("0.3", "Fix ABC-1", 0, 3)]);
        CardEvent leftOut = new FoldersLeftOut([@"D:\work\fix\repo"]).EventFor("fix", new DateTimeOffset(2026, 12, 31, 10, 0, 0, TimeSpan.Zero));

        StandupReport report = new StandupBuilder().Build(new StandupRecords(Span, TimeZoneInfo.Utc, [card], [bugs]) { CardEvents = [leftOut] });

        Assert.That(report.Projects.Single().Items.Single().Lines.Select(line => line.Text),
            Has.Member("Started without a folder that no longer exists at 10:00."));
    }
}
