using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Tests.Duties;

namespace Theseus.Tests.ViewModels;

/// <summary>A card that ended without handing in its document: what is said, the three ways on, and the reasons kept.</summary>
[TestFixture]
public class LostReportTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
    private const string Words = "  We have what we need.\r\n\r\nThe spike answered it. ";

    private string _directory = string.Empty;
    private LinkBook _book = null!;
    private ChainsViewModel _chains = null!;
    private List<WorkstreamCardViewModel> _cards = null!;
    private readonly List<ReasonAsked> _asked = [];
    private readonly List<string> _askedForReport = [];
    private readonly List<(string Link, string Reason)> _sentBack = [];
    private string? _answer;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-lost-{Guid.NewGuid():N}");
        _book = new LinkBook(new LinkStateStore(Path.Combine(_directory, "links.json")), new DutyTestClock(Nine));
        _cards = [Card("spike"), Card("lead")];
        _asked.Clear();
        _askedForReport.Clear();
        _sentBack.Clear();
        _answer = Words;
        _chains = new ChainsViewModel(_book, () => _cards, () => BriefFolder.DefaultName, () => { }, _ => { });
        _chains.Decisions = _chains.Decisions with
        {
            AskReason = asked =>
            {
                _asked.Add(asked);

                return _answer;
            },
            AskForReport = link =>
            {
                _askedForReport.Add(link.Id);

                return null;
            },
            SendBack = (link, reason) =>
            {
                _sentBack.Add((link, reason));

                return null;
            },
        };
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Test]
    public void TheRow_SaysWhatHappened_InPlainWords()
    {
        Assert.That(Lost().Lost!.Text, Is.EqualTo("spike ended without handing in its document."));
    }

    [Test]
    public void AskForTheReport_AsksItsCard_AndNeedsNoReason()
    {
        NeedsYouRowViewModel row = Lost();

        row.Lost!.AskForReportCommand.Execute(null);

        Assert.That((_askedForReport.Single(), _asked.Count), Is.EqualTo((row.Link.Id, 0)));
    }

    [Test]
    public void AcceptWithoutAReport_KeepsTheReasonWordForWord()
    {
        Lost().Lost!.AcceptWithoutReportCommand.Execute(null);

        Link link = Owed;
        Assert.That(link.SatisfiedUtc, Is.Not.Null);
        Assert.That((link.History.Single().Kind, link.History.Single().Reason), Is.EqualTo((LinkReasonKind.AcceptedWithoutReport, Words)));
        Assert.That(_asked.Single(), Is.EqualTo(ReasonAsked.ToAcceptWithoutAReport));
    }

    [Test]
    public void NotNeeded_ClosesTheLink_AndKeepsTheReasonWordForWord()
    {
        Lost().Lost!.NotNeededCommand.Execute(null);

        Link link = Owed;
        Assert.That(link.IsActive, Is.False);
        Assert.That((link.History.Single().Kind, link.History.Single().Reason), Is.EqualTo((LinkReasonKind.NotNeeded, Words)));
    }

    [TestCase(null)]
    [TestCase("  \r\n ")]
    public void WithNoReason_NothingIsDecided(string? answer)
    {
        _answer = answer;
        LostReportViewModel lost = Lost().Lost!;

        lost.AcceptWithoutReportCommand.Execute(null);
        lost.NotNeededCommand.Execute(null);

        Assert.That((Owed.IsActive, Owed.SatisfiedUtc, Owed.History.Count), Is.EqualTo((true, (DateTimeOffset?)null, 0)));
    }

    [Test]
    public void TheLinksTab_ShowsWhyASpecWentBack_AmongTheReasonsGivenOnLinks_InOrder()
    {
        _chains.SpecsSentBack = card => card == "lead" ? [new SentBack("lead", "spec", "Say who reads it.\r\nAnd when.", Nine.AddHours(1))] : [];
        Lost();
        _chains.ShowFor("lead");
        _chains.Related.Single(row => row.Link.Kind == LinkKind.ReportsBack).Lost!.NotNeededCommand.Execute(null);
        _chains.Update();

        Assert.That(_chains.Reasons.Select(reason => reason.Words), Is.EqualTo(new[] { Words, "Say who reads it.\r\nAnd when." }));
        Assert.That(_chains.Reasons[1].Heading, Does.StartWith("Spec sent back, 22 Dec"));
    }

    [Test]
    public void TheLinksTab_OffersTheSameThree_AndShowsTheReasonsOnceTheLinkIsClosed()
    {
        Lost();
        _chains.ShowFor("lead");

        _chains.Related.Single(row => row.Link.Kind == LinkKind.ReportsBack).Lost!.NotNeededCommand.Execute(null);
        _chains.Update();

        Assert.That(_chains.Related.Select(row => row.Link.Kind), Does.Not.Contain(LinkKind.ReportsBack));
        Assert.That(_chains.Reasons.Single().Words, Is.EqualTo(Words));
        Assert.That(_chains.Reasons.Single().Heading, Does.StartWith("Not needed, 22 Dec").And.EndsWith("spike → lead"));
    }

    [Test]
    public void AReportThatWaits_CanBeMarkedSatisfied_OrSentBack_EachWithAReason()
    {
        _book.Add(LinkKind.HandsOver, "lead", "spike");
        string id = _book.Add(LinkKind.ReportsBack, "spike", "lead", output: @"C:\work\REPORT.md").Link!.Id;
        _book.Report("spike", "session-1", [], @"C:\work\REPORT.md", "Found it.", "go");
        _chains.Update();
        _chains.ShowFor("lead");
        RelatedLinkViewModel row = _chains.Related.Single(row => row.Link.Kind == LinkKind.ReportsBack);

        Assert.That((row.SatisfyCommand.CanExecute(null), row.SendBackCommand.CanExecute(null), row.NotNeededCommand.CanExecute(null)), Is.EqualTo((true, true, false)));

        row.SendBackCommand.Execute(null);
        row.SatisfyCommand.Execute(null);

        Assert.That(_sentBack.Single(), Is.EqualTo((id, Words)));
        Assert.That(Owed.History.Single().Reason, Is.EqualTo(Words));
    }

    private Link Owed => _book.All.Single(link => link.Kind == LinkKind.ReportsBack);

    private NeedsYouRowViewModel Lost()
    {
        _book.Add(LinkKind.HandsOver, "lead", "spike");
        _book.Add(LinkKind.ReportsBack, "spike", "lead", output: @"C:\work\REPORT.md");
        _cards[0].LastStartedUtc = Nine.AddHours(1);
        _cards[0].LastRunCrashed = true;
        _chains.Update();

        return _chains.NeedsYou.Single();
    }

    private static WorkstreamCardViewModel Card(string key) =>
        new(new Workstream(key, key, "#208DD7", false, @"C:\work", [], "Carry on.", 0, "New", false, false, false, null, [], null, Nine));
}
