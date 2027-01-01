using Theseus.App.ViewModels;
using Theseus.Model.Links;
using Theseus.Model.Proposals;

namespace Theseus.Tests.ViewModels;

/// <summary>Approving a proposal gives the window back at once, and makes its card once.</summary>
[TestFixture]
public class ApprovalInBackgroundTests
{
    private const string Parent = "ledger-lead";
    private const string Made = "cache-spike";

    private HeldReads _held = null!;
    private ShellFixture _fixture = null!;
    private ProposalBook _book = null!;
    private WorkstreamProposal _proposal = null!;
    private ProposalWindowViewModel _window = null!;
    private bool _isClosed;

    private ShellViewModel Shell => _fixture.Shell;

    [SetUp]
    public void SetUp()
    {
        _isClosed = false;
        _held = new HeldReads();
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 17, 13, 36, 0, TimeSpan.Zero));
        _fixture.Card(Parent);
        Shell.Refresh();
        LinkBook links = new(new LinkStateStore(Path.Combine(_fixture.Folders.Data, "links.json")), _fixture.Clock);
        Shell.Chains = new ChainsViewModel(links, () => [.. Shell.Board.Cards], () => "briefs", Shell.Refresh, _ => { });
        _book = new ProposalBook(new ProposalStateStore(Path.Combine(_fixture.Folders.Data, "proposals.json")), _fixture.Clock);
        Shell.Chains.Proposals = new ProposalsViewModel(_book, () => [.. Shell.Board.Cards], Shell.ReviewProposal);
        string brief = Path.Combine(_fixture.Folders.Data, "BRIEF.md");
        File.WriteAllText(brief, "Find out whether the cache helps.");
        _proposal = _book.Propose(Parent, "a-session", new ProposalRequest("Cache spike", brief, false, null, "A verdict.", [], null),
            new ProposalCheckResult(null, [])).Proposal!;
        Shell.ShowProposalWindow = window => _window = window;
        Shell.ReviewProposal(_proposal);
        _window.Closing += (_, _) => _isClosed = true;
        Shell.ReadOffThread = _held.Run;
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void Approving_WritesNothingUntilTheBackgroundRuns_ThenMakesTheCard_AndClosesTheWindow()
    {
        _window.ApproveCommand.Execute(null);
        bool isWrittenAtThePress = _fixture.Plans.Keys().Contains(Made);
        string said = Shell.BusyLine.Text;
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(isWrittenAtThePress, Is.False);
            Assert.That(said, Is.EqualTo("Making Cache spike…"));
            Assert.That(Shell.Board.Card(Made)?.Title, Is.EqualTo("Cache spike"));
            Assert.That(_isClosed, Is.True);
        });
    }

    [Test]
    public void WhileTheCardIsBeingMade_ItCannotBeApprovedAgain_FromTheWindowOrASession_NorRejected()
    {
        _window.ApproveCommand.Execute(null);
        bool canPress = _window.ApproveCommand.CanExecute(null) || _window.AskRejectCommand.CanExecute(null);
        string? refusal = Shell.ApproveFromSession(_proposal, startNow: false).GetAwaiter().GetResult().Refusal;
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(canPress, Is.False);
            Assert.That(refusal, Is.EqualTo("The card for Cache spike is being made already."));
            Assert.That(_fixture.Plans.Keys(), Is.EquivalentTo(new[] { Parent, Made }));
        });
    }

    [Test]
    public void WhenTheCardCannotBeWritten_TheWindowAndTheNoticeSayWhy_AndTheProposalStillWaits()
    {
        _window.ApproveCommand.Execute(null);
        Directory.Delete(Shell.Board.Card(Parent)!.Workstream.WorkingDirectory, recursive: true);
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(_isClosed, Is.False);
            Assert.That(_window.Notice + _window.Block, Does.Contain("is not there"));
            Assert.That(_window.IsApproving, Is.False);
            Assert.That(_book.Find(_proposal.Id)?.IsPending, Is.True);
        });
    }
}
