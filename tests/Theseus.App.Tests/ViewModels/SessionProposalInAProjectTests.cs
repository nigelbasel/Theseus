using Theseus.App.ViewModels;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Model.Proposals;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// A card a project's session proposes is made in that project, with its row in the project file, or not made at all:
/// never a card on the main board that the owner must move.
/// </summary>
[TestFixture]
public class SessionProposalInAProjectTests
{
    private const string Project = "a-project";

    private const string LeadsObjective =
        "## Phase 0: Start\n\n### Objective 0.1: Something\n- [ ] A criterion.\n\n**Pipeline:** feature\n"
        + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n| lead | lead | owner/lead | a-repo |\n";

    private static readonly DateTimeOffset Nine = new(2026, 12, 9, 9, 0, 0, TimeSpan.Zero);

    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;
    private ProposalBook _proposals = null!;
    private string _brief = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(Nine);
        _projects = TestProjectsFolder.Create();
        _fixture.Card("lead");
        _projects.Write($"{Project}/{ProjectFile.FileName}", TestProjectsFolder.ProjectText("A project", body: LeadsObjective));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
        LinkBook links = new(new LinkStateStore(Path.Combine(_fixture.Folders.Data, "links.json")), _fixture.Clock);
        ChainsViewModel chains = new(links, () => [.. _fixture.Shell.Board.Cards], () => "briefs", _fixture.Shell.Refresh, _ => { });
        _fixture.Shell.Chains = chains;
        _proposals = new ProposalBook(new ProposalStateStore(Path.Combine(_fixture.Folders.Data, "proposals.json")), _fixture.Clock);
        chains.Proposals = new ProposalsViewModel(_proposals, () => [.. _fixture.Shell.Board.Cards], _fixture.Shell.ReviewProposal);
        _brief = Path.Combine(_fixture.Folders.Data, "BRIEF.md");
        File.WriteAllText(_brief, "Do the thing.");
        _fixture.Shell.Reconcile.Run();

        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return _fixture.Shell.Board.Card("lead")?.Workstream.Project == Project;
        }, TimeSpan.FromSeconds(10)), Is.True, "the lead was never placed in the project");
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    [Test]
    public void CreateForSession_FromALeadTheProjectNames_MakesTheCardInTheProject_WithItsRow()
    {
        ProposalApproval made = _fixture.Shell.CreateForSession(Propose(), startNow: false).GetAwaiter().GetResult();

        AssertMadeInTheProject(made);
    }

    [Test]
    public void CreateForSession_BeforeTheBoardHasPlacedTheLead_StillMakesTheCardInTheProject()
    {
        WorkstreamCardViewModel lead = _fixture.Shell.Board.Card("lead")!;
        lead.Workstream = lead.Workstream with { Project = null, Slug = null };

        ProposalApproval made = _fixture.Shell.CreateForSession(Propose(), startNow: false).GetAwaiter().GetResult();

        AssertMadeInTheProject(made);
    }

    [Test]
    public void CreateForSession_WhileTheBoardIsStillReading_MakesTheCardInTheProject_AndLeavesTheLeadInIt()
    {
        // The card is written first; every read of the board after it stays under way.
        int asked = 0;
        _fixture.Shell.ReadOffThread = (_, work) => asked++ == 0 ? Task.FromResult(work()) : new TaskCompletionSource<Action>().Task;

        ProposalApproval made = _fixture.Shell.CreateForSession(Propose(), startNow: false).GetAwaiter().GetResult();

        AssertMadeInTheProject(made);
        Assert.That(_fixture.Shell.Board.Card("lead")?.Workstream.Project, Is.EqualTo(Project));
    }

    [TestCase("9.9", "follow-on", "9.9")]
    [TestCase("0.1", "lead", "lead")]
    public void AProjectThatCannotTakeTheCard_MakesNone_AndSaysWhy(string objective, string slug, string why)
    {
        ProposalApproval made = _fixture.Shell.CreateForSession(Propose(objective, slug), startNow: true).GetAwaiter().GetResult();

        AssertNothingMade(made, why);
    }

    [Test]
    public void AProjectWhoseFileCannotBeWritten_TakesNoCard_AndNoneIsMadeOnTheMainBoard()
    {
        string file = Path.Combine(_projects.Home(Project), ProjectFile.FileName);
        WorkstreamProposal proposal = Propose();
        File.SetAttributes(file, FileAttributes.ReadOnly);

        try
        {
            AssertNothingMade(_fixture.Shell.CreateForSession(proposal, startNow: true).GetAwaiter().GetResult(), Project);
        }
        finally
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }
    }

    [Test]
    public void ACardStartedAsItWasProposed_ThatOpensNoSession_IsToldToTheLeadThatProposedIt()
    {
        _fixture.Shell.CreateForSession(Propose(), startNow: true).GetAwaiter().GetResult();
        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return _fixture.Runs.Count == 1;
        }, TimeSpan.FromSeconds(10)), Is.True, "the new card was never launched");

        _fixture.Shell.StartLost("follow-on", "its tab closed before a session opened in it");

        Assert.That(_fixture.Stores.OwnerEvents.All().Where(told => told.CardKey == "lead").Select(told => told.Text), Is.EqualTo(new[]
        {
            "Follow on, which you asked to start, did not start after all: its tab closed before a session opened in it.",
        }));
    }

    private void AssertNothingMade(ProposalApproval made, string why)
    {
        Assert.Multiple(() =>
        {
            Assert.That(made.Key, Is.Null);
            Assert.That(made.Refusal, Does.Contain(why));
            Assert.That(_fixture.Shell.Board.Cards.Select(card => card.Key), Is.EqualTo(new[] { "lead" }));
            Assert.That(_fixture.Runs.Count, Is.Zero);
        });
    }

    private WorkstreamProposal Propose(string objective = "0.1", string slug = "follow-on") =>
        _proposals.Propose("lead", "lead-session",
            new ProposalRequest("Follow on", _brief, false, null, "Done.", [], null) { Objective = objective, Slug = slug },
            new ProposalCheckResult(null, [])).Proposal!;

    private void AssertMadeInTheProject(ProposalApproval made)
    {
        Assert.Multiple(() =>
        {
            Assert.That(made.Refusal, Is.Null);
            Assert.That(_fixture.Shell.Board.Card("follow-on")?.Workstream.Project, Is.EqualTo(Project));
            Assert.That(File.ReadAllText(Path.Combine(_projects.Home(Project), ProjectFile.FileName)),
                Does.Contain("| follow-on | follow-on |"));
        });
    }
}
