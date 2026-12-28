using Theseus.App.Services;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Model.Settings;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Projects;

/// <summary>What a project's lead is told of criteria nobody works on.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class UnattendedWorkTests
{
    private const string Row = "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n";
    private const string Body = "## Phase 0: Start\n\n### Objective 0.1: Lead it\n- [ ] Led.\n\n**Pipeline:** freeform\n" + Row + "| lead | lead | none | a-repo |\n\n"
        + "### Objective 0.2: Search (Under way)\n- [x] It finds.\n- [ ] It sorts.\n- [ ] It pages.\n  Waiting: owner: how many to a page\n\n"
        + "**Pipeline:** feature\n" + Row + "| piece | piece | owner/piece | a-repo |\n";

    private static readonly DateTimeOffset Nine = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private ShellFixture _fixture = null!;
    private ProjectFile _file = null!;
    private List<BoardSnapshotCard> _cards = [];
    private List<Link> _links = [];
    private HashSet<string> _running = [];
    private List<(string Card, string Text)> _told = [];
    private bool _isHeld;
    private bool _isArchiveShown;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(Nine);
        _file = Plan(Body);
        _cards = [Card("lead"), Card("piece")];
        _links = [];
        _running = [];
        _told = [];
        _isHeld = false;
        _isArchiveShown = false;
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void ACriterionNobodyWorksOn_IsToldToTheLeadOnce_ByTitle_AtTheSecondLook()
    {
        UnattendedWork work = Work();
        work.Look();

        Assert.That(_told, Is.Empty, "a card may be between two sessions");

        work.Look();
        work.Look();

        Assert.That(_told, Has.Count.EqualTo(1));
        Assert.That(_told[0].Card, Is.EqualTo("lead"));
        Assert.That(_told[0].Text, Does.Contain("- Search: It sorts.").And.Not.Contain("It pages").And.Not.Contain("It finds").And.Not.Contain("0.2").And.Not.Contain("Led."));
    }

    [Test]
    public void ALeadToldBeforeTheseusRestarted_IsNotToldAgain()
    {
        LookTwice();
        LookTwice();

        Assert.That(_told, Has.Count.EqualTo(1));
    }

    [Test]
    public void ACriterionLeftAgain_AfterACardWorkedOnIt_IsToldAgain()
    {
        LookTwice();
        _cards = [Card("lead"), Card("piece", Nine.AddHours(1))];
        _fixture.Clock.UtcNow = Nine.AddHours(2);
        LookTwice();

        Assert.That(_told, Has.Count.EqualTo(2));
    }

    [Test]
    public void ACardAtWorkOnTheObjective_AnswersForItsCriteria()
    {
        _running.Add("piece");
        LookTwice();

        Assert.That(_told, Is.Empty);
    }

    [Test]
    public void ACardBeingChecked_AnswersForItsCriteria()
    {
        BoardSnapshotCard review = Card("review");
        _cards.Add(review with { Workstream = review.Workstream with { ChecksFor = "piece" } });
        _running.Add("review");
        LookTwice();

        Assert.That(_told, Is.Empty);
    }

    [Test]
    public void AReportWaitingForTheOwner_AnswersForItsCriteria()
    {
        _links.Add(new Link("lk-1", LinkKind.ReportsBack, "piece", "lead", Nine, Link.MadeOnTheBoard, "REPORT.md", LatestReport: Report()));
        LookTwice();

        Assert.That(_told, Is.Empty);
    }

    [Test]
    public void ACardThatMovedOnToAnotherObjective_DoesNotAnswerForThisOne()
    {
        _file = Plan(Body + "\n### Objective 0.3: Export\n- [ ] It exports.\n\n**Pipeline:** feature\n" + Row + "| piece | piece-two | owner/piece-two | a-repo |\n");
        _running.Add("piece");
        LookTwice();

        Assert.That(_told.Single().Text, Does.Contain("It sorts."));
    }

    [Test]
    public void AnObjectiveNotUnderWay_IsNotLookedAt()
    {
        _file = Plan(Body.Replace(" (Under way)", string.Empty, StringComparison.Ordinal));
        LookTwice();

        Assert.That(_told, Is.Empty);
    }

    [Test]
    public void AProjectTheOwnerHolds_IsLeftAlone()
    {
        _isHeld = true;
        LookTwice();

        Assert.That(_told, Is.Empty);
    }

    [Test]
    public void WhileTheArchiveIsShown_NothingIsTold()
    {
        _isArchiveShown = true;
        LookTwice();

        Assert.That(_told, Is.Empty);
    }

    private void LookTwice()
    {
        UnattendedWork work = Work();
        work.Look();
        work.Look();
    }

    private UnattendedWork Work() => new(new ProjectWatchShell
    {
        Stores = _fixture.Stores, Cards = () => _cards, IsArchiveShown = () => _isArchiveShown, Links = () => _links, Projects = () => [_file],
        LeadOfProject = file => ProjectLead.KeyOf(file, new Dictionary<string, string>()), IsHeld = _ => _isHeld, IsRunning = _running.Contains,
        TellLead = (card, text) => _told.Add((card, text)), Now = () => _fixture.Clock.UtcNow, RequestOf = _ => null,
        Grants = () => new Dictionary<string, ProjectBranchGrant>(), LeadOf = _ => null, OffThread = (_, _) => Task.CompletedTask, Git = new MergedGitServer(),
    });

    private static ProjectFile Plan(string body) => ProjectFileReader.Read("a-project", TestProjectsFolder.ProjectText("A project", body: body)).File!;

    private static LinkReport Report() => new(Nine, "session", "REPORT.md", "Done.", null);

    private static BoardSnapshotCard Card(string key, DateTimeOffset? started = null) => new(
        new Workstream(key, $"Card {key}", "#208DD7", false, @"C:\work", [], "Carry on.", 0, "New", false, false, false, null, [], null, Nine),
        string.Empty, default, false, false, started, false);
}
