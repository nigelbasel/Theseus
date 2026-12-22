using Theseus.Model.Links;
using Theseus.Tests.Duties;

namespace Theseus.Tests.Links;

/// <summary>A link whose writer ended without handing in its document is accepted or closed for a reason, and keeps every reason it was ever given.</summary>
[TestFixture]
public class LinkReasonsTests
{
    private const string Words = "  the scenarios are another project's\n\n- so leave them out  ";
    private static readonly DateTimeOffset Nine = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);

    private string _directory = string.Empty;
    private LinkBook _book = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = Directory.CreateTempSubdirectory("link-reasons").FullName;
        _book = Open();
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    private LinkBook Open() => new(new LinkStateStore(Path.Combine(_directory, "links.json")), new DutyTestClock(Nine));

    private (Link HandOver, Link ReportBack) Linked()
    {
        Link handOver = _book.Add(LinkKind.HandsOver, "lead", "build", @"C:\work\BRIEF.md").Link!;

        return (handOver, _book.Add(LinkKind.ReportsBack, "build", "lead", @"C:\work\REPORT.md").Link!);
    }

    [Test]
    public void AcceptedWithoutAReport_IsSatisfied_AndSaysWhy()
    {
        Link link = _book.AcceptWithoutReport(Linked().ReportBack.Id, "it is in the pull request").Link!;

        Assert.That((link.SatisfiedUtc, link.SatisfiedBy), Is.EqualTo((Nine, "without a report: it is in the pull request")));
        Assert.That(link.History, Is.EqualTo(new[] { new LinkReason(Nine, LinkReasonKind.AcceptedWithoutReport, "it is in the pull request") }));
    }

    [Test]
    public void AReportBackNotNeeded_IsClosed_AndNobodyWaitsForIt()
    {
        (Link handOver, Link reportBack) = Linked();

        _book.CloseAsNotNeeded(reportBack.Id, "the work was dropped");

        Assert.That(_book.Active.Select(link => link.Id), Is.EqualTo(new[] { handOver.Id }));
        Assert.That(_book.All.Single(link => link.Id == reportBack.Id).History.Single().Decided, Is.EqualTo("Not needed"));
    }

    [Test]
    public void AHandOverNotNeeded_HoldsNothingBack_AndTheReaderStillReportsBack()
    {
        (Link handOver, Link reportBack) = Linked();
        LinkCard[] cards = [new("lead", "Lead", false, false, false, null, false, false), new("build", "Build", false, false, false, null, false, false)];
        Assert.That(new LinkStatus(_book.Active, cards).ReadinessOf("build"), Is.EqualTo(CardReadiness.Waiting));

        _book.CloseAsNotNeeded(handOver.Id, "told in the brief");

        LinkStatus status = new(_book.Active, cards);
        Assert.Multiple(() =>
        {
            Assert.That(status.ReadinessOf("build"), Is.EqualTo(CardReadiness.None));
            Assert.That(status.WaitingOn("build"), Is.Empty);
            Assert.That(status.ParentLink("build")?.From, Is.EqualTo("lead"));
            Assert.That(_book.Active.Select(link => link.Id), Does.Contain(reportBack.Id));
        });
    }

    [TestCase("")]
    [TestCase(" \n ")]
    public void NeitherIsDone_WithoutAReason(string reason)
    {
        string id = Linked().ReportBack.Id;

        Assert.That(new[] { _book.AcceptWithoutReport(id, reason).Refusal, _book.CloseAsNotNeeded(id, reason).Refusal },
            Is.All.EqualTo("Say why; the reason is kept with the link."));
    }

    [Test]
    public void ADocumentHandedInMeanwhile_IsReadInstead()
    {
        string id = Linked().ReportBack.Id;
        _book.Report("build", "session", [id], @"C:\work\REPORT.md", "Done.", null);

        Assert.That(new[] { _book.AcceptWithoutReport(id, "no").Refusal, _book.CloseAsNotNeeded(id, "no").Refusal },
            Is.All.EqualTo("Its document has been handed in: read it, then accept it or send it back."));
    }

    [Test]
    public void EveryReason_IsKept_WordForWord_AcrossARestart()
    {
        string id = Linked().ReportBack.Id;
        _book.Report("build", "session", [id], @"C:\work\REPORT.md", "Done.", null);
        _book.Reject(id, Words);
        _book.Satisfy(id, "good enough after all");

        Assert.That(Open().All.Single(link => link.Id == id).History, Is.EqualTo(new[]
        {
            new LinkReason(Nine, LinkReasonKind.SentBack, Words),
            new LinkReason(Nine, LinkReasonKind.MarkedSatisfied, "good enough after all"),
        }));
    }

    [Test]
    public void LinksSavedBeforeReasonsWereKept_ReadWithNone()
    {
        File.WriteAllText(Path.Combine(_directory, "links.json"),
            """[{ "id": "lk-1", "kind": "ReportsBack", "from": "build", "to": "lead", "createdUtc": "2026-12-01T09:00:00+00:00", "createdBy": "board", "output": "R.md" }]""");

        Assert.That(Open().All.Single().History, Is.Empty);
    }
}
