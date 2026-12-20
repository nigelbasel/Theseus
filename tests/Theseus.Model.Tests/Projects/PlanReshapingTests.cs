using NUnit.Framework;
using Theseus.Model.Domain;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;
using Theseus.Model.Projects.UseCases;

namespace Theseus.Tests.Projects;

[TestFixture]
public sealed class PlanReshapingTests
{
    private static readonly DateOnly _today = new(2026, 12, 15);

    private static Project Example() => new(new ProjectState(new ProjectId("p"), "shop", "The shop")
    {
        NextId = 100,
        Sections =
        [
            new Rounds([new PlanRound(1, "Round 1", new DateOnly(2026, 1, 1), "The first requirements", "owner"), new PlanRound(2, "Prices", new DateOnly(2026, 2, 1), "Reopened 1.3", "owner")]),
            new Phase("p1", 1, "Build")
            {
                Objectives =
                [
                    new Objective("o1", "1.1", "Sell")
                    {
                        Criteria =
                        [
                            new Criterion("c1", "It sells") { Waiting = "work: after 1.3" },
                            new Criterion("c2", "It ships") { IsMet = true, Evidence = "see 1.2" },
                        ],
                        Members = [new Member("m1", "seller", "seller", "none", "shop")],
                    },
                    new Objective("o2", "1.2", "Post") { Criteria = [new Criterion("c3", "It posts")] },
                    new Objective("o3", "1.3", "Price") { Criteria = [new Criterion("c4", "It prices") { IsMet = true, Evidence = "PR 3" }] },
                    new Objective("o4", "1.4", "Empty") { Intro = "Nothing yet.\n[criteria to be written]" },
                ],
            },
            new Phase("p2", 2, "Grow")
            {
                Objectives =
                [
                    new Objective("o5", "2.1", "Advertise") { Criteria = [new Criterion("c5", "It sells") ] },
                    new Objective("o6", "2.2", "Lessons") { Criteria = [new Criterion("c6", "Lessons are kept")] },
                ],
            },
            new Decisions([new Decision("2026-01-01", "Objective 1.3 added", "owner")]),
        ],
    });

    private static Project Reshaped(IPlanReshaping change)
    {
        Project project = Example();
        project.Begin("lead", new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));
        project.Reshape(change, _today).OrRefuse();

        return project;
    }

    private static string Numbered(Project project) => string.Join(", ", project.Objectives.Select(each => $"{each.Number} {each.Title}"));

    private static ProjectRefusalKind? Refusal(IPlanReshaping change) => Example().Reshape(change, _today).Refusal?.Kind;

    [Test]
    public void AnObjectiveMovedToAnotherPhase_ClosesItsGap_AndOpensAPlaceAfterTheObjectiveNamed()
    {
        Project project = Reshaped(new MoveObjective("1.2", "Post", 2, "2.1"));

        Assert.That(Numbered(project), Is.EqualTo("1.1 Sell, 1.2 Price, 1.3 Empty, 2.1 Advertise, 2.2 Post, 2.3 Lessons"));
    }

    [Test]
    public void AnObjectiveMovedWithinItsPhase_TakesItsNewPlace_AndTheOthersCloseUpAroundIt()
    {
        Project project = Reshaped(new MoveObjective("1.1", "Sell", 1, "1.3"));

        Assert.That(Numbered(project), Is.EqualTo("1.1 Post, 1.2 Price, 1.3 Sell, 1.4 Empty, 2.1 Advertise, 2.2 Lessons"));
    }

    [Test]
    public void AnObjectiveMovedToStart_GoesFirstInThePhase()
    {
        Project project = Reshaped(new MoveObjective("2.2", "Lessons", 1, MoveObjective.First));

        Assert.That(Numbered(project), Is.EqualTo("1.1 Lessons, 1.2 Sell, 1.3 Post, 1.4 Price, 1.5 Empty, 2.1 Advertise"));
    }

    [Test]
    public void AnObjectiveMovedWithNoPlace_GoesToTheEndOfThePhase()
    {
        Project project = Reshaped(new MoveObjective("1.1", "Sell", 2, null));

        Assert.That(Numbered(project), Is.EqualTo("1.1 Post, 1.2 Price, 1.3 Empty, 2.1 Advertise, 2.2 Lessons, 2.3 Sell"));
    }

    [Test]
    public void AMove_TakesTheObjectivesCriteriaTicksAndCardsWithIt()
    {
        Objective moved = Reshaped(new MoveObjective("1.1", "Sell", 2, null)).Objectives.Single(each => each.Title == "Sell");

        Assert.That((moved.Criteria.Count, moved.Criteria[1].IsMet, moved.Criteria[1].Evidence, moved.Members.Single().Card),
            Is.EqualTo((2, true, "see 1.1", "seller")));
    }

    [Test]
    public void AMove_RenumbersTheReferencesTheseusWrites_InWaitingEvidenceAndRounds()
    {
        Project project = Reshaped(new MoveObjective("1.1", "Sell", 2, null));
        Objective sell = project.Objectives.Single(each => each.Title == "Sell");

        Assert.That((sell.Criteria[0].Waiting, sell.Criteria[1].Evidence, project.Rounds[1].Why),
            Is.EqualTo(("work: after 1.2", "see 1.1", "Reopened 1.2")));
    }

    [Test]
    public void AMove_LeavesTheDecisionsAsWritten()
    {
        Project project = Reshaped(new MoveObjective("1.1", "Sell", 2, null));

        Assert.That(project.Decisions[0].Text, Is.EqualTo("Objective 1.3 added"));
    }

    [Test]
    public void AMove_LeavesADecisionRowNamingBothPlacesByTitle()
    {
        Decision row = Reshaped(new MoveObjective("1.2", "Post", 2, "2.1")).Decisions[^1];

        Assert.That((row.Date, row.By, row.Text), Is.EqualTo(("2026-12-15", "lead",
            "Moved objective 'Post' from phase 1, Build, after 'Sell', to phase 2, Grow, after 'Advertise'; renumbered 1.2 to 2.2, 1.3 to 1.2, 1.4 to 1.3, 2.2 to 2.3")));
    }

    [Test]
    public void AMove_IsInTheHistory_UnderTheNumberItHad()
    {
        HistoryEntry entry = Reshaped(new MoveObjective("1.2", "Post", 2, "2.1")).State.History[0];

        Assert.That((entry.Kind, entry.Subject), Is.EqualTo((ProjectChangeKind.ObjectiveMoved, "1.2")));
    }

    [Test]
    public void AMoveToWhereItIs_IsRefused()
    {
        Assert.That(Refusal(new MoveObjective("1.2", "Post", 1, "1.1")), Is.EqualTo(ProjectRefusalKind.SamePlace));
    }

    [Test]
    public void AMoveOfAnObjectiveWhoseTitleChanged_IsRefused()
    {
        Assert.That(Refusal(new MoveObjective("1.2", "Postage", 2, null)), Is.EqualTo(ProjectRefusalKind.TitleChangedSince));
    }

    [Test]
    public void AMoveAfterAnObjectiveOfAnotherPhase_IsRefused()
    {
        Assert.That(Refusal(new MoveObjective("1.2", "Post", 2, "1.1")), Is.EqualTo(ProjectRefusalKind.NotInPhase));
    }

    [Test]
    public void AMoveToAPhaseThePlanHasNot_IsRefused()
    {
        Assert.That(Refusal(new MoveObjective("1.2", "Post", 9, null)), Is.EqualTo(ProjectRefusalKind.NoSuchPhase));
    }

    [Test]
    public void ACriterionMoved_GoesToTheEndOfTheOtherObjective_WithItsTickAndEvidence()
    {
        Project project = Reshaped(new MoveCriterion("1.1", 1, "It ships", "1.2"));

        Assert.That((project.Objectives[0].Criteria.Count, project.Objectives[1].Criteria[^1]),
            Is.EqualTo((1, new Criterion("c2", "It ships") { IsMet = true, Evidence = "see 1.2" })));
    }

    [Test]
    public void ACriterionMovedIntoAnObjectiveWithNone_TakesThePlaceOfItsPlaceholder()
    {
        Objective empty = Reshaped(new MoveCriterion("1.1", 1, "It ships", "1.4")).Objectives[3];

        Assert.That((empty.Criteria.Single().Text, empty.Intro), Is.EqualTo(("It ships", "Nothing yet.")));
    }

    [Test]
    public void ACriterionMoved_LeavesADecisionRowNamingBothPlaces()
    {
        Assert.That(Reshaped(new MoveCriterion("1.1", 1, "It ships", "2.2")).Decisions[^1].Text, Is.EqualTo(
            "Moved criterion 'It ships', met, with its evidence, from objective 'Sell' in phase 1, Build to objective 'Lessons' in phase 2, Grow"));
    }

    [Test]
    public void ACriterionMovedToAnObjectiveThatHasIt_IsRefused()
    {
        Assert.That(Refusal(new MoveCriterion("1.1", 0, "It sells", "2.1")), Is.EqualTo(ProjectRefusalKind.CriterionTwice));
    }

    [Test]
    public void ACriterionThatNoLongerReadsAsShown_IsNotMoved()
    {
        Assert.That(Refusal(new MoveCriterion("1.1", 0, "It sold", "1.2")), Is.EqualTo(ProjectRefusalKind.ChangedSince));
    }

    [Test]
    public void ACriterionRemoved_IsGone_AndItsDecisionRowSaysWhy()
    {
        Project project = Reshaped(new RemoveCriterion("1.1", 0, "It sells", "delivered by 2.1"));

        Assert.That((project.Objectives[0].Criteria.Single().Text, project.Decisions[^1].Text), Is.EqualTo(("It ships",
            "Removed criterion 'It sells' from objective 'Sell' in phase 1, Build: delivered by 2.1")));
    }

    [Test]
    public void ACriterionMergedIntoAnUnmetOne_PassesOnItsTickAndEvidence()
    {
        Project project = Reshaped(new MergeCriterion("1.3", 0, "It prices", "1.2", 0, "It posts"));

        Assert.That((project.Objectives[2].Criteria.Count, project.Objectives[1].Criteria.Single()),
            Is.EqualTo((0, new Criterion("c3", "It posts") { IsMet = true, Evidence = "PR 3" })));
    }

    [Test]
    public void ACriterionMergedIntoAMetOne_LeavesTheKeptOneAsItWas()
    {
        Project project = Reshaped(new MergeCriterion("1.2", 0, "It posts", "1.3", 0, "It prices"));

        Assert.That(project.Objectives[2].Criteria.Single(), Is.EqualTo(new Criterion("c4", "It prices") { IsMet = true, Evidence = "PR 3" }));
    }

    [Test]
    public void ACriterionMerged_LeavesADecisionRowNamingBothPlaces()
    {
        Assert.That(Reshaped(new MergeCriterion("2.1", 0, "It sells", "1.1", 0, "It sells")).Decisions[^1].Text, Is.EqualTo(
            "Merged criterion 'It sells' of objective 'Advertise' in phase 2, Grow into criterion 'It sells' of objective 'Sell' in phase 1, Build"));
    }

    [Test]
    public void ACriterionMergedIntoItself_IsRefused()
    {
        Assert.That(Refusal(new MergeCriterion("1.2", 0, "It posts", "1.2", 0, "It posts")), Is.EqualTo(ProjectRefusalKind.SamePlace));
    }

    [Test]
    public void AnEmptyObjectiveRemoved_ClosesItsPhaseUp_AndLeavesADecisionRow()
    {
        Project project = Reshaped(new MoveObjective("1.4", "Empty", 1, "1.1"));
        project.Reshape(new RemoveObjective("1.2", "Empty", "nothing to do"), _today).OrRefuse();

        Assert.That((Numbered(project), project.Decisions[^1].Text), Is.EqualTo((
            "1.1 Sell, 1.2 Post, 1.3 Price, 2.1 Advertise, 2.2 Lessons",
            "Removed the empty objective 'Empty' in phase 1, Build: nothing to do; renumbered 1.3 to 1.2, 1.4 to 1.3")));
    }

    [Test]
    public void AnObjectiveWithCriteria_IsNotRemoved()
    {
        Assert.That(Refusal(new RemoveObjective("1.2", "Post")), Is.EqualTo(ProjectRefusalKind.HasCriteria));
    }

    [Test]
    public void AnObjectiveWithCards_IsNotRemoved()
    {
        Project project = Example();
        project.Reshape(new MoveCriterion("1.1", 0, "It sells", "1.2"), _today).OrRefuse();
        project.Reshape(new MoveCriterion("1.1", 0, "It ships", "1.2"), _today).OrRefuse();

        Assert.That(project.Reshape(new RemoveObjective("1.1", "Sell"), _today).Refusal?.Kind, Is.EqualTo(ProjectRefusalKind.HasCards));
    }

    [Test]
    public void AnObjectiveMerged_GivesItsCriteriaToTheOther_FoldingAnyItHasAlready()
    {
        Project project = Reshaped(new MergeObjectives("2.1", "Advertise", "1.1", "Sell"));

        Assert.That(string.Join(", ", project.Objectives[0].Criteria.Select(each => each.Text)), Is.EqualTo("It sells, It ships"));
    }

    [Test]
    public void AnObjectiveMerged_ClosesItsPlace_AndReferencesToItFollowTheOneItWentInto()
    {
        Project project = Example();
        project.Reshape(new MoveCriterion("1.1", 0, "It sells", "1.2"), _today).OrRefuse();
        project.Reshape(new MergeObjectives("1.3", "Price", "2.2", "Lessons"), _today).OrRefuse();

        Assert.That((Numbered(project), project.Objectives[1].Criteria[^1].Waiting, project.Rounds[1].Why), Is.EqualTo((
            "1.1 Sell, 1.2 Post, 1.3 Empty, 2.1 Advertise, 2.2 Lessons", "work: after 2.2", "Reopened 2.2")));
    }

    [Test]
    public void AnObjectiveMerged_KeepsItsProseUnderTheOthers()
    {
        Project project = Reshaped(new MergeObjectives("1.4", "Empty", "1.3", "Price"));

        Assert.That(project.Objectives[2].Outro, Is.EqualTo("Nothing yet."));
    }

    [Test]
    public void AnObjectiveMerged_LeavesADecisionRowNamingBothPlaces()
    {
        Assert.That(Reshaped(new MergeObjectives("2.2", "Lessons", "1.3", "Price")).Decisions[^1].Text, Is.EqualTo(
            "Merged objective 'Lessons' in phase 2, Grow into 'Price' in phase 1, Build, with its criterion"));
    }

    [Test]
    public void AnEmptyObjectiveMerged_LeavesADecisionRowThatNamesNoCriteria()
    {
        Assert.That(Reshaped(new MergeObjectives("1.4", "Empty", "1.3", "Price")).Decisions[^1].Text, Is.EqualTo(
            "Merged objective 'Empty' in phase 1, Build into 'Price' in phase 1, Build"));
    }

    [Test]
    public void AnObjectiveWithCards_IsNotMerged()
    {
        Assert.That(Refusal(new MergeObjectives("1.1", "Sell", "1.2", "Post")), Is.EqualTo(ProjectRefusalKind.HasCards));
    }

    [Test]
    public void AMoveToStart_OfTheObjectiveFirstAlready_IsRefused()
    {
        Assert.That(Refusal(new MoveObjective("1.1", "Sell", 1, MoveObjective.First)), Is.EqualTo(ProjectRefusalKind.SamePlace));
    }

    [Test]
    public void AMoveToTheEnd_OfTheObjectiveLastAlready_IsRefused()
    {
        Assert.That(Refusal(new MoveObjective("2.2", "Lessons", 2, null)), Is.EqualTo(ProjectRefusalKind.SamePlace));
    }

    [Test]
    public void AnObjectiveMovedOutOfALaterPhase_TakesTheStateOfThePhaseItGoesTo()
    {
        Project project = new(Example().State with
        {
            Sections = [.. Example().State.Sections.Select(section => section is Phase { Number: 2 } phase ? phase with { IsLater = true } : section)],
        });
        project.Reshape(new MoveObjective("2.1", "Advertise", 1, null), _today).OrRefuse();

        Assert.That(project.Objectives.Single(each => each.Title == "Advertise").IsLater, Is.False);
    }

    [Test]
    public void AnObjectivePutOffInItsOwnPhase_StaysPutOffWhenMoved()
    {
        Project project = new(Example().State with
        {
            Sections = [.. Example().State.Sections.Select(section => section is Phase { Number: 1 } phase
                ? phase with { Objectives = [.. phase.Objectives.Select(each => each.Number == "1.2" ? each with { IsLater = true } : each)] }
                : section)],
        });
        project.Reshape(new MoveObjective("1.2", "Post", 2, null), _today).OrRefuse();

        Assert.That(project.Objectives.Single(each => each.Title == "Post").IsLater, Is.True);
    }

    [Test]
    public void ARenumbering_LeavesNumbersThatAreNotReferences_SuchAsAVersion()
    {
        Project project = new(Example().State with
        {
            Sections = [.. Example().State.Sections.Select(section => section is Phase { Number: 1 } phase
                ? phase with { Objectives = [.. phase.Objectives.Select(each => each.Number == "1.2"
                    ? each with { Criteria = [new Criterion("c9", "It posts") { IsMet = true, Evidence = "v1.3 of the client, see 1.3" }] }
                    : each)] }
                : section)],
        });
        project.Reshape(new MoveObjective("1.1", "Sell", 2, null), _today).OrRefuse();

        Assert.That(project.Objectives.Single(each => each.Title == "Post").Criteria[0].Evidence, Is.EqualTo("v1.3 of the client, see 1.2"));
    }

    [TestCase(0, 1, "It ships")]
    [TestCase(1, 0, "It sells")]
    public void ACriterionMergedIntoAnotherOfItsOwnObjective_LeavesTheKeptOne(int gone, int kept, string left)
    {
        string[] texts = ["It sells", "It ships"];
        Project project = Reshaped(new MergeCriterion("1.1", gone, texts[gone], "1.1", kept, texts[kept]));

        Assert.That(project.Objectives[0].Criteria.Select(each => each.Text), Is.EqualTo(new[] { left }));
    }

    [Test]
    public void AMoveInAPhaseWithAGap_KeepsTheNumbersOfObjectivesItDoesNotPass()
    {
        Project project = new(Example().State with
        {
            Sections = [.. Example().State.Sections.Select(section => section is Phase { Number: 2 } phase
                ? phase with { Objectives = [phase.Objectives[0], phase.Objectives[1] with { Number = "2.5" }] }
                : section)],
        });
        project.Reshape(new MoveObjective("1.4", "Empty", 2, null), _today).OrRefuse();

        Assert.That(Numbered(project), Is.EqualTo("1.1 Sell, 1.2 Post, 1.3 Price, 2.1 Advertise, 2.5 Lessons, 2.6 Empty"));
    }
}
