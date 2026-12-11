using NUnit.Framework;
using Theseus.Model.Domain;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;
using Theseus.Model.Settings;

namespace Theseus.Tests.Projects;

[TestFixture]
public sealed class ProjectTests
{
    private static readonly DateOnly _today = new(2026, 1, 2);

    private static Project Example() => new(new ProjectState(new ProjectId("p"), "shop", "The shop")
    {
        NextId = 100,
        Sections =
        [
            new Note("Acceptance criteria", "It sells."),
            new Phase("p1", 1, "Build")
            {
                Objectives =
                [
                    new Objective("o1", "1.1", "Sell")
                    {
                        Criteria =
                        [
                            new Criterion("c1", "It sells") { Waiting = "owner: Which price? Options: low or high; work: after 1.2" },
                            new Criterion("c2", "It ships") { IsMet = true, Evidence = "see 1.2 and v1.2.3" },
                        ],
                        Members = [new Member("m1", "seller", "seller", "none", "shop"), new Member("m2", "packer", "packer", "b", "shop") { What = "packs" }],
                    },
                    new Objective("o2", "1.2", "Post") { Intro = "Prose.\n[criteria to be written]" },
                    new Objective("o3", "1.3", "Last"),
                ],
            },
            new Phase("p2", 2, "Grow") { IsLater = true },
        ],
    });

    [Test]
    public void ATick_MeetsTheCriterion_AndIsInTheHistory()
    {
        Project project = Example();
        project.Begin("seller", new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));

        project.TickCriterion("1.1", 0, "It sells", true, "PR 1");

        HistoryEntry entry = project.State.History.Single();
        Assert.Multiple(() =>
        {
            Assert.That(project.Objectives[0].Criteria[0] is { IsMet: true, Evidence: "PR 1" });
            Assert.That(entry, Is.EqualTo(new HistoryEntry(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), "seller",
                ProjectChangeKind.CriterionMet, "1.1 #1")));
        });
    }

    [Test]
    public void AnUntick_TakesTheEvidenceAway()
    {
        Project project = Example();

        project.TickCriterion("1.1", 1, "It ships", false, null);

        Assert.That(project.Objectives[0].Criteria[1] is { IsMet: false, Evidence: null });
    }

    [Test]
    public void ACriterionChangedSinceItWasShown_IsNotTicked()
    {
        Project project = Example();
        ProjectState before = project.State;

        ProjectDecision<CriterionTick> decided = project.TickCriterion("1.1", 0, "It sold", true, "PR 1");

        Assert.Multiple(() =>
        {
            Assert.That(decided.Refusal?.Kind, Is.EqualTo(ProjectRefusalKind.ChangedSince));
            Assert.That(project.State, Is.SameAs(before));
        });
    }

    [Test]
    public void AnObjectiveAfterAnother_MovesTheLaterOnesDown_AndTheReferencesToThem()
    {
        Project project = Example();

        ObjectiveAddition added = project.AddObjective(1, "New", ["It is"], after: "1.1").Change!;

        Assert.Multiple(() =>
        {
            Assert.That(added is { Number: "1.2", Moved: "1.2 to 1.3, 1.3 to 1.4" });
            Assert.That(project.Objectives.Select(objective => $"{objective.Number} {objective.Title}"),
                Is.EqualTo(new[] { "1.1 Sell", "1.2 New", "1.3 Post", "1.4 Last" }));
            Assert.That(project.Objectives[0].Criteria[0].Waiting, Does.EndWith("work: after 1.3"));
            Assert.That(project.Objectives[0].Criteria[1].Evidence, Is.EqualTo("see 1.3 and v1.2.3"));
            Assert.That(project.Objectives[2].Id, Is.EqualTo("o2"));
        });
    }

    [Test]
    public void AnObjectiveAtTheEndOfALaterPhase_IsPutOffToo()
    {
        Project project = Example();

        project.AddObjective(2, "New", []);

        Assert.That(project.Objectives[^1] is { Number: "2.1", IsLater: true });
    }

    [Test]
    public void TheFirstCriteria_ReplaceThePlaceholder()
    {
        Project project = Example();

        CriteriaAddition added = project.SetCriteria("1.2", ["One", "Two"]).Change!;

        Assert.Multiple(() =>
        {
            Assert.That(added.First, Is.Zero);
            Assert.That(project.Objectives[1].Intro, Is.EqualTo("Prose."));
            Assert.That(project.Objectives[1].Criteria.Select(criterion => criterion.Id), Is.EqualTo(new[] { "c100", "c101" }));
        });
    }

    [Test]
    public void TheSameCriterionTwice_IsRefused() =>
        Assert.That(Example().SetCriteria("1.1", ["It sells"]).Refusal?.Kind, Is.EqualTo(ProjectRefusalKind.CriterionTwice));

    [Test]
    public void TheFirstNewRound_NamesTheOneBefore_FromTheFirstDecision()
    {
        Project project = Example();
        project.RecordDecision(new DateOnly(2025, 5, 5), "Begin", "owner");

        RoundRecord round = project.RecordRound(new RoundRecord("More", "It grew", "owner", _today, ["1.2"])).Change!;

        Assert.Multiple(() =>
        {
            Assert.That(round.Number, Is.EqualTo(2));
            Assert.That(project.Rounds, Is.EqualTo(new[]
            {
                new PlanRound(1, "Round 1", new DateOnly(2025, 5, 5), "The first requirements", "owner"),
                new PlanRound(2, "More", _today, "It grew", "owner"),
            }));
            Assert.That(project.State.Sections[1], Is.InstanceOf<Rounds>());
            Assert.That(project.Objectives.Select(objective => objective.Round), Is.EqualTo(new[] { 1, 2, 1 }));
        });
    }

    [Test]
    public void AnAnsweredAsk_Goes_AndTheOthersStay()
    {
        Project project = Example();

        project.ClearAsks(WaitCriteria(project, asks => asks.IsOwner));

        Assert.That(project.Objectives[0].Criteria[0].Waiting, Is.EqualTo("work: after 1.2"));
    }

    [Test]
    public void AnAskGoneSinceItWasShown_IsRefused()
    {
        Project project = Example();
        IReadOnlyList<WaitCriterion> shown = WaitCriteria(project, asks => asks.IsOwner);
        project.ClearAsks(shown);

        Assert.Throws<ProjectEditRefusedException>(() => project.ClearAsks(shown));
    }

    [Test]
    public void ADecision_StartsTheSection_AndKeepsItsColumns()
    {
        Project project = Example();

        project.RecordDecision(_today, "This | that", "owner");

        Assert.That(project.Decisions.Single(), Is.EqualTo(new Decision("2026-01-02", "This / that", "owner")));
    }

    [Test]
    public void ACardWhoseRecordsFolderIsTaken_IsRefused() =>
        Assert.That(() => Example().AddMember("1.2", new ProjectWorkstreamRow("other", "seller", "none", "shop", 0)),
            Throws.TypeOf<ProjectEditRefusedException>().With.Message.Contains("already in shop, for seller"));

    [Test]
    public void CardsTakenOut_GoBackWhereTheyWere()
    {
        Project project = Example();

        IReadOnlyList<ClearedRow> taken = project.TakeMembers(["seller", "packer"]);
        int left = project.Objectives[0].Members.Count;
        project.PutBackMembers(taken);

        Assert.Multiple(() =>
        {
            Assert.That(left, Is.Zero);
            Assert.That(project.Objectives[0].Members.Select(member => (member.Card, member.Branch, member.What)),
                Is.EqualTo(new[] { ("seller", "none", (string?)null), ("packer", "b", "packs") }));
        });
    }

    [Test]
    public void TheState_IsDone_OnlyWhenEveryCriterionIsMet()
    {
        Project project = Example();
        project.TickCriterion("1.1", 0, "It sells", true, "PR 1");
        Phase phase = project.Phases[0];
        ProjectStates states = new(new HashSet<string> { "packer" });

        Assert.Multiple(() =>
        {
            Assert.That(phase.Objectives.Select(objective => states.Of(objective, phase)),
                Is.EqualTo(new[] { PlanState.Done, PlanState.Next, PlanState.Next }));
            Assert.That(states.Of(phase), Is.EqualTo(PlanState.UnderWay));
            Assert.That(states.Of(project.Phases[1]), Is.EqualTo(PlanState.Later));
        });
    }

    private static List<WaitCriterion> WaitCriteria(Project project, Func<WaitingAsk, bool> which) =>
    [
        .. project.Objectives.SelectMany(objective => objective.Criteria.SelectMany((criterion, index) =>
            (criterion.Wait?.Asks ?? []).Where(which).Select(ask => new WaitCriterion(objective.Number, objective.Title, index, criterion.Text, ask.What)))),
    ];
}
