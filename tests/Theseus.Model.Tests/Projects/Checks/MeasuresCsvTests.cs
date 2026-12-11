using Theseus.Model.Projects;
using static Theseus.Tests.Projects.Checks.CheckPasses;
using static Theseus.Tests.Projects.Checks.MeasuredPieces;

namespace Theseus.Tests.Projects.Checks;

/// <summary>The Measures tab's CSV: a line for each pass, and for each time a step was sent back.</summary>
[TestFixture]
public class MeasuresCsvTests
{
    private static readonly DateTimeOffset Friday = new(2026, 12, 4, 9, 30, 0, TimeSpan.Zero);

    private static string[][] Lines(string? reason = null)
    {
        PieceOfWork piece = Piece("build", "b",
            Pass(1, [Finding("1.1", FindingKind.Tests)], run: 410, failed: 2, scenarios: [new ScenarioVerdict("login", false, "blank")]), Pass(2));
        SentBack[] sent = reason is null ? [] : [new SentBack("b", "report", reason, Friday, "theseus", "build")];
        string text = new MeasuresCsv(new ProjectMeasures("theseus", [piece], sent, TimeZoneInfo.Utc)).Text;

        return [.. text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split(','))];
    }

    [Test]
    public void EachPass_IsALine_WithItsFiguresUnderTheirHeadings()
    {
        string[][] lines = Lines();
        Dictionary<string, string> first = lines[0].Zip(lines[1]).ToDictionary(cell => cell.First, cell => cell.Second);

        Assert.That(lines, Has.Length.EqualTo(3));
        Assert.That(new[] { "Record", "Objective", "Step", "When", "Pass", "Came right", "Tests run", "Tests failed", "Hidden scenarios failed",
            "Findings", "Findings: tests", "Findings: naming" }.Select(heading => first[heading]),
            Is.EqualTo(new[] { "Pass", "1.1", "The build step", "2026-12-04 09:00", "1", "no", "410", "2", "1", "1", "1", "0" }));
    }

    [Test]
    public void ASendBack_IsALine_WithWhatWentBackAndWhy_UnderTheSameHeadings()
    {
        string[][] lines = Lines("no diagrams");
        Dictionary<string, string> sent = lines[0].Zip(lines[3]).ToDictionary(cell => cell.First, cell => cell.Second);

        Assert.That(lines.Select(line => line.Length), Has.All.EqualTo(lines[0].Length));
        Assert.That((sent["Record"], sent["When"], sent["What was sent back"], sent["Reason"], sent["Pass"]),
            Is.EqualTo(("Sent back", "2026-12-04 09:30", "report", "no diagrams", string.Empty)));
    }

    [Test]
    public void AReasonWithACommaAQuoteOrALineBreak_StaysOneCell()
    {
        PieceOfWork piece = Piece("build", "b");
        SentBack sent = new("b", "report", "split \"it\", then\nagain", Friday, "theseus", "build");

        Assert.That(new MeasuresCsv(new ProjectMeasures("theseus", [piece], [sent], TimeZoneInfo.Utc)).Text,
            Does.EndWith(",report,\"split \"\"it\"\", then\nagain\"\r\n"));
    }
}
