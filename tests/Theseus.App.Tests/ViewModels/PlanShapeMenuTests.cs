using NUnit.Framework;
using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Model.Projects.UseCases;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// An objective's menu on the board reshapes the plan with the same use cases the tools make: what the owner chooses
/// becomes the change a session would send.
/// </summary>
[TestFixture]
public sealed class PlanShapeMenuTests
{
    private readonly List<IPlanReshaping> _made = [];
    private readonly Queue<int?> _choices = new();

    private static ProjectObjective Objective(string number, string title, int criteria = 0, bool hasCard = false) => new(number, title,
        [.. Enumerable.Range(1, criteria).Select(at => new ProjectCriterion($"{title} {at}", false, at))], [],
        hasCard ? [new ProjectWorkstreamRow("card", "slug", "b", "r", 1)] : [], 1);

    private static readonly ProjectFile File = new("p", "P", "kit", "main",
    [
        new ProjectPhase(1, "Build", string.Empty, [Objective("1.1", "Sell", 2, hasCard: true), Objective("1.2", "Spare"), Objective("1.3", "Post", 1)], 1),
        new ProjectPhase(2, "Grow", string.Empty, [Objective("2.1", "Lessons", 1)], 1),
    ]);

    private static Project ThreeObjectives() => new(new ProjectState(new Theseus.Model.Primitives.ProjectId("p"), "p", "P")
    {
        Sections =
        [
            new Phase("p1", 1, "Build") { Objectives = [new Theseus.Model.Projects.Objective("o1", "1.1", "Sell"), new Theseus.Model.Projects.Objective("o2", "1.2", "Spare")] },
            new Phase("p2", 2, "Grow") { Objectives = [new Theseus.Model.Projects.Objective("o3", "2.1", "Lessons")] },
        ],
    });

    [SetUp]
    public void SetUp()
    {
        _made.Clear();
        _choices.Clear();
    }

    private PlanShapeMenu Menu(string number) => new(File.Objectives.Single(each => each.Number == number), File,
        new PlanShapeAsks((_, _, _) => _choices.Dequeue(), (_, _, _) => "a reason"), (change, _) => _made.Add(change));

    private void Run(string number, string label) => Menu(number).Items.Single(item => item.Label == label).Command.Execute(null);

    [Test]
    public void AnObjectiveWithCardsAndCriteria_OffersToMoveIt_AndToMoveMergeOrRemoveACriterion()
    {
        Assert.That(Menu("1.1").Items.Select(item => item.Label), Is.EqualTo(new[]
        {
            "Move objective…", "Move a criterion…", "Merge a criterion…", "Remove a criterion…",
        }));
    }

    [Test]
    public void TheOnlyCriterionInThePlan_CannotBeMerged_ForThereIsNoneToMergeItInto()
    {
        ProjectFile plan = new("p", "P", "kit", "main",
        [
            new ProjectPhase(1, "Build", string.Empty, [Objective("1.1", "Sell", 1), Objective("1.2", "Spare")], 1),
        ]);
        PlanShapeMenu menu = new(plan.Objectives[0], plan, new PlanShapeAsks((_, _, _) => null, (_, _, _) => null), (_, _) => { });

        Assert.That(menu.Items.Single(item => item.Label == "Merge a criterion…").IsEnabled, Is.False);
    }

    [Test]
    public void AnObjectiveWhoseCriteriaHaveOthersInThePlan_CanMergeOne()
    {
        Assert.That(Menu("1.3").Items.Single(item => item.Label == "Merge a criterion…").IsEnabled, Is.True);
    }

    [Test]
    public void AnEmptyObjective_OffersToMergeOrRemoveIt()
    {
        Assert.That(Menu("1.2").Items.Select(item => item.Label), Is.EqualTo(new[] { "Move objective…", "Merge into objective…", "Remove objective…" }));
    }

    [Test]
    public void MoveObjective_ListsEachPhasesFirstPlaceAndEachObjectiveToFollow_AndMakesTheMove()
    {
        _choices.Enqueue(3);

        Run("1.2", "Move objective…");

        Assert.That(_made.Single(), Is.EqualTo(new MoveObjective("1.2", "Spare", 2, "2.1")));
    }

    [Test]
    public void MoveObjective_DoesNotOfferWhereItIsAlready()
    {
        List<string> offered = [];
        PlanShapeMenu menu = new(File.Objectives[1], File, new PlanShapeAsks((_, _, items) =>
        {
            offered.AddRange(items);

            return null;
        }, (_, _, _) => null), (_, _) => { });

        menu.Items[0].Command.Execute(null);

        Assert.That(offered, Is.EqualTo(new[]
        {
            "Phase 1, Build: first", "Phase 1, Build: after 1.3 Post", "Phase 2, Grow: first", "Phase 2, Grow: after 2.1 Lessons",
        }));
    }

    [Test]
    public void MoveObjective_ChosenFirst_MovesItToTheStartOfThatPhase()
    {
        _choices.Enqueue(0);

        Run("1.3", "Move objective…");

        Assert.That(_made.Single(), Is.EqualTo(new MoveObjective("1.3", "Post", 1, MoveObjective.First)));
    }

    [Test]
    public void MergeIntoObjective_MakesTheMergeIntoTheOneChosen()
    {
        _choices.Enqueue(2);

        Run("1.2", "Merge into objective…");

        Assert.That(_made.Single(), Is.EqualTo(new MergeObjectives("1.2", "Spare", "2.1", "Lessons")));
    }

    [Test]
    public void RemoveObjective_KeepsTheReasonGiven()
    {
        Run("1.2", "Remove objective…");

        Assert.That(_made.Single(), Is.EqualTo(new RemoveObjective("1.2", "Spare", "a reason")));
    }

    [Test]
    public void MoveACriterion_AsksWhichAndWhere_AndMakesTheMove()
    {
        _choices.Enqueue(1);
        _choices.Enqueue(1);

        Run("1.1", "Move a criterion…");

        Assert.That(_made.Single(), Is.EqualTo(new MoveCriterion("1.1", 1, "Sell 2", "1.3")));
    }

    [Test]
    public void MergeACriterion_ListsEveryOtherCriterion_AndFoldsItIntoTheOneChosen()
    {
        _choices.Enqueue(0);
        _choices.Enqueue(2);

        Run("1.1", "Merge a criterion…");

        Assert.That(_made.Single(), Is.EqualTo(new MergeCriterion("1.1", 0, "Sell 1", "2.1", 0, "Lessons 1")));
    }

    [Test]
    public void RemoveACriterion_KeepsTheReasonGiven()
    {
        _choices.Enqueue(0);

        Run("1.3", "Remove a criterion…");

        Assert.That(_made.Single(), Is.EqualTo(new RemoveCriterion("1.3", 0, "Post 1", "a reason")));
    }

    [Test]
    public void ACancelledChoice_MakesNoChange()
    {
        _choices.Enqueue(null);

        Run("1.2", "Move objective…");

        Assert.That(_made, Is.Empty);
    }

    [Test]
    public void TheBoardsChange_IsWrittenThroughTheProjectsReshape_WithItsDecisionRow()
    {
        Project written = ThreeObjectives();
        ProjectViewEdits edits = ProjectViewFileEdits.For("p", (_, edit, _, _, _) => edit(written), () => null, (_, _, _) => "a reason", () => { }, choose: (_, _, _) => 3, fileOf: () => File,
            today: () => new DateOnly(2026, 12, 15));

        edits.ShapeItems!(File.Objectives[1]).Single(item => item.Label == "Move objective…").Command.Execute(null);

        Assert.That((string.Join(", ", written.Objectives.Select(each => $"{each.Number} {each.Title}")), written.Decisions.Single().By),
            Is.EqualTo(("1.1 Sell, 2.1 Lessons, 2.2 Spare", Theseus.Model.Projects.Project.Owner)));
    }

    [Test]
    public void AnAnswerRecordedInThePlan_IsToldAsADecisionToo()
    {
        Project written = ThreeObjectives();
        written.RecordDecision(new DateOnly(2026, 12, 14), "An earlier one", Project.Owner);
        List<string> decisions = [];
        ProjectViewEdits edits = ProjectViewFileEdits.For("p", (_, edit, _, then, _) =>
            {
                edit(written);
                then!();
            }, () => null, (_, _, _) => null, () => { }, decided: decisions.Add);

        edits.EditFile!(plan => plan.RecordDecision(new DateOnly(2026, 12, 15), "Which shop? → Both", Project.Owner), "Recorded.");
        edits.EditFile!(plan => plan.SetTitle("P", "Shops"), "Renamed.");

        Assert.That(decisions, Is.EqualTo(new[] { "Which shop? → Both" }));
    }

    [TestCase(true, TestName = "AChangeWritten_TellsTheDecisionItRecorded")]
    [TestCase(false, TestName = "AChangeRefused_TellsNoDecision")]
    public void TheDecision_IsToldOnceWritten(bool isWritten)
    {
        Project written = ThreeObjectives();
        List<string> decisions = [];
        ProjectViewEdits edits = ProjectViewFileEdits.For("p", (_, edit, _, then, refused) =>
            {
                edit(written);
                (isWritten ? then! : refused)();
            }, () => null, (_, _, _) => "a reason", () => { }, choose: (_, _, _) => 3, fileOf: () => File,
            today: () => new DateOnly(2026, 12, 15), decided: decisions.Add);

        edits.ShapeItems!(File.Objectives[1]).Single(item => item.Label == "Move objective…").Command.Execute(null);

        Assert.That(decisions, Is.EqualTo(isWritten ? new[] { written.Decisions.Single().Text } : []));
    }
}
