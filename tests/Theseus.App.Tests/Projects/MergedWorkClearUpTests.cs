using Theseus.App.Services;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Settings;
using Theseus.Model.Worktrees;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Projects;

/// <summary>When a finished card's merged work is cleared up, and what its project's lead is told of what is not.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class MergedWorkClearUpTests
{
    private const string Primary = "owner/project";

    private static readonly DateTimeOffset Nine = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private ShellFixture _fixture = null!;
    private MergedGitServer _git = null!;
    private List<BoardSnapshotCard> _cards = [];
    private List<Link> _links = [];
    private Dictionary<string, ProjectBranchGrant> _grants = [];
    private Dictionary<string, string> _branches = [];
    private HashSet<string> _running = [];
    private List<string> _told = [];
    private bool _isArchiveShown;
    private Action _whileAsked = () => { };
    private MergedWorkClearUp _clearUp = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(Nine);
        _git = new MergedGitServer();
        _cards = [];
        _links = [];
        _branches = [];
        _grants = new() { ["a-project"] = new ProjectBranchGrant(Nine.AddDays(-7), Primary) };
        _running = [];
        _told = [];
        _isArchiveShown = false;
        _whileAsked = () => { };
        Add("piece");
        Accept("piece", Nine.AddHours(-1));
        _clearUp = new MergedWorkClearUp(new ProjectWatchShell
        {
            Stores = _fixture.Stores, Cards = () => _cards, IsArchiveShown = () => _isArchiveShown, Links = () => _links, Grants = () => _grants,
            RequestOf = card => _branches.GetValueOrDefault(card.Key) is { } branch ? new WorktreeRequest(card.Key, branch, "", null, "a-project", Primary, null, null) : null,
            Projects = () => [], LeadOfProject = _ => "lead", IsHeld = _ => false, IsRunning = _running.Contains, LeadOf = _ => "lead", TellLead = (_, text) => _told.Add(text),
            OffThread = (_, work) =>
            {
                Action apply = work();
                _whileAsked();
                apply();

                return Task.CompletedTask;
            },
            Git = _git, Now = () => _fixture.Clock.UtcNow,
        });
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _git.Dispose();
    }

    [Test]
    public async Task AFinishedCard_WhoseWorkIsMerged_IsClearedUpOnce_AndItsCardSaysSo()
    {
        await _clearUp.Look();
        int asked = _git.Asked;
        await LookLater();

        Assert.That(_git.Deleted, Is.EqualTo(new[] { "owner/piece" }));
        Assert.That(Events("piece"), Is.EqualTo(new[] { CardEventKind.ClearedUp }));
        Assert.That(_told, Is.Empty);
        Assert.That(_git.Asked, Is.EqualTo(asked), "not looked at again");
    }

    [Test]
    public async Task ACardWithASession_IsLeftAlone()
    {
        _running.Add("piece");

        await AssertLeftAlone();
    }

    [Test]
    public async Task ACardWhoseReportWaitsForTheOwner_IsLeftAlone()
    {
        _links.Clear();
        Accept("piece", null);

        await AssertLeftAlone();
    }

    [Test]
    public async Task ACardThatOwesNoReport_IsLeftAlone()
    {
        _links.Clear();

        await AssertLeftAlone();
    }

    [Test]
    public async Task AProjectWithNoBranchRules_IsLeftAlone()
    {
        _grants.Clear();

        await AssertLeftAlone();
    }

    [Test]
    public async Task BranchRulesGrantedForAnotherPrimary_ClearNothing()
    {
        _grants["a-project"] = new ProjectBranchGrant(Nine, "owner/another");

        await AssertLeftAlone();
    }

    [Test]
    public async Task BranchRulesForPullRequestsIntoTheTrunk_ClearNothing()
    {
        _grants["a-project"] = _grants["a-project"] with { Kind = BranchGrantKind.ItemBranches };

        await AssertLeftAlone();
    }

    [Test]
    public async Task WhileTheArchiveIsShown_NothingIsClearedUp()
    {
        _isArchiveShown = true;

        await AssertLeftAlone();
    }

    [Test]
    public async Task ABranchACardStillAtWorkShares_IsLeftAlone()
    {
        Add("second");
        _branches["second"] = "owner/piece";

        await AssertLeftAlone();
    }

    [TestCase(false, 1)]
    [TestCase(true, 0)]
    public async Task ItsReviewCardInTheSameWorktree_HoldsIt_OnlyWhileItRuns(bool isRunning, int cleared)
    {
        Add("review");
        Change("review", card => card with { ChecksFor = "piece", WorkingDirectory = _cards[0].Workstream.WorkingDirectory });
        _branches.Remove("review");
        _git.Worktree = _cards[0].Workstream.WorkingDirectory;

        if (isRunning)
        {
            _running.Add("review");
        }

        await _clearUp.Look();

        Assert.That(_git.Deleted, Has.Count.EqualTo(cleared));
    }

    [TestCase(false, 0)]
    [TestCase(true, 1)]
    public async Task AnUnfinishedCardInTheSameWorktree_HoldsIt_UnlessArchived(bool isArchived, int cleared)
    {
        Add("second");
        Change("second", card => card with { IsArchived = isArchived, WorkingDirectory = _cards[0].Workstream.WorkingDirectory });
        _git.Worktree = _cards[0].Workstream.WorkingDirectory;
        await _clearUp.Look();

        Assert.That(_git.Deleted, Has.Count.EqualTo(cleared));
    }

    [Test]
    public async Task ABranchTheServerWillNotDelete_IsToldAtOnce_AndNotAgain()
    {
        _git.RefusesDeletion = true;
        await _clearUp.Look();

        Assert.That(_told.Single(), Does.Contain("Card piece").And.Contain("the server refused to delete it"));

        await LookLater();

        Assert.That(_told, Has.Count.EqualTo(1));
        Assert.That(Events("piece"), Is.EqualTo(new[] { CardEventKind.LeftUncleared }));
        Assert.That(_git.Deleted, Is.Empty, "the clone keeps it, so it is found again");
    }

    [Test]
    public async Task ACardWithTwoRepos_OneMerged_SaysAtOnceWhatWent_AndLaterWhatWasKept()
    {
        AddSecondRepo();
        _git.IsMerged = false;
        _git.OnlyIn = "two";
        await _clearUp.Look();

        Assert.That(Events("piece"), Is.EqualTo(new[] { CardEventKind.ClearedUp }));
        Assert.That(Said("piece"), Does.Contain("owner-piece-one").And.Not.Contain("owner-piece-two"));
        Assert.That(_told, Is.Empty);

        _git.Gone.Add("one");
        await LookLater();

        Assert.That(_told.Single(), Does.Contain("owner-piece-two").And.Not.Contain("owner-piece-one"));

        _git.IsMerged = true;
        await LookLater();

        Assert.That(Events("piece"), Is.EqualTo(new[] { CardEventKind.ClearedUp, CardEventKind.LeftUncleared, CardEventKind.ClearedUp }));
        Assert.That(_fixture.Stores.CardEvents.For("piece")[^1].Text, Does.Contain("owner-piece-two").And.Not.Contain("owner-piece-one"));
    }

    [Test]
    public async Task ACardWithTwoRepos_WhereOneWillNotGo_SaysWhatWent_AndWhatDidNot()
    {
        AddSecondRepo();
        _git.RefusesDeletion = true;
        _git.OnlyIn = "two";
        await _clearUp.Look();

        Assert.That(Events("piece"), Is.EqualTo(new[] { CardEventKind.ClearedUp, CardEventKind.LeftUncleared }));
        Assert.That(Said("piece"), Does.Contain("owner-piece-one").And.Not.Contain("owner-piece-two"));
        Assert.That(_told.Single(), Does.Contain("owner-piece-two").And.Not.Contain("owner-piece-one"));
    }

    [Test]
    public async Task AServerThatCannotBeRead_IsAskedAgain_EvenWithNoLocalBranch()
    {
        _git.HasLocalBranch = false;
        _git.IsUnreadable = true;
        await _clearUp.Look();

        Assert.That(Events("piece"), Is.Empty);

        _git.IsUnreadable = false;
        await LookLater();

        Assert.That(Events("piece"), Is.EqualTo(new[] { CardEventKind.ClearedUp }));
    }

    [Test]
    public async Task ACardStartedWhileGitWasAsked_KeepsItsBranch()
    {
        _whileAsked = () => _running.Add("piece");
        await _clearUp.Look();

        Assert.That(_git.Asked, Is.GreaterThan(0), "it was looked at");
        Assert.That(_git.Deleted, Is.Empty);
    }

    [Test]
    public async Task WorkThePrimaryDoesNotHold_IsToldToTheLeadOnce_AndOnlyWhenItStillHoldsAtTheNextLook()
    {
        _git.IsMerged = false;
        await _clearUp.Look();

        Assert.That(_told, Is.Empty, "it may be on its way");

        await LookLater();
        await LookLater();

        Assert.That(_told, Has.Count.EqualTo(1));
        Assert.That(_told[0], Does.Contain("Card piece").And.Contain("does not hold every commit"));
        Assert.That(Events("piece"), Is.EqualTo(new[] { CardEventKind.LeftUncleared }));
        Assert.That(_git.Deleted, Is.Empty);
    }

    [Test]
    public async Task SeveralCardsLeft_AreToldInOneMessage()
    {
        _git.IsMerged = false;
        Add("second");
        Accept("second", Nine.AddHours(-1));
        await _clearUp.Look();
        await LookLater();

        Assert.That(_told, Has.Count.EqualTo(1));
        Assert.That(_told[0], Does.Contain("Card piece").And.Contain("Card second"));
    }

    [Test]
    public async Task ACardLookedAtLessThanAnHourAgo_IsNotLookedAt()
    {
        _git.IsMerged = false;
        await _clearUp.Look();
        int asked = _git.Asked;
        _fixture.Clock.UtcNow = Nine.AddMinutes(59);
        await _clearUp.Look();

        Assert.That(_git.Asked, Is.EqualTo(asked));
    }

    private void Add(string key)
    {
        _branches[key] = $"owner/{key}";
        _cards.Add(new BoardSnapshotCard(
            new Workstream(key, $"Card {key}", "#208DD7", false, _git.FolderOn($"owner/{key}"), [], "Carry on.", 0, "New", false, false, false, null, [], null, Nine),
            string.Empty, default, false, false, null, false));
    }

    private void AddSecondRepo() => Change("piece", card => card with { AddDirectories = [_git.FolderOn("owner/piece", "two")] });

    private string Said(string card) => _fixture.Stores.CardEvents.For(card).First(each => each.Kind == CardEventKind.ClearedUp).Text;

    private void Change(string key, Func<Workstream, Workstream> change)
    {
        int at = _cards.FindIndex(card => card.Key == key);
        _cards[at] = _cards[at] with { Workstream = change(_cards[at].Workstream) };
    }

    private void Accept(string card, DateTimeOffset? at) =>
        _links.Add(new Link($"lk-{card}", LinkKind.ReportsBack, card, "lead", Nine.AddDays(-1), Link.MadeOnTheBoard, "REPORT.md", at));

    private IEnumerable<CardEventKind> Events(string card) => _fixture.Stores.CardEvents.For(card).Select(each => each.Kind);

    private Task LookLater()
    {
        _fixture.Clock.UtcNow = _fixture.Clock.UtcNow.AddHours(1);

        return _clearUp.Look();
    }

    private async Task AssertLeftAlone()
    {
        await _clearUp.Look();

        Assert.That(_git.Asked, Is.Zero);
        Assert.That(Events("piece"), Is.Empty);
    }
}
