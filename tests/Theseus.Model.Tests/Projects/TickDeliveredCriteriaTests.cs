using Theseus.Model.Projects;
using Theseus.Model.Projects.UseCases;

namespace Theseus.Tests.Projects;

/// <summary>
/// When the owner accepts a report, the criteria its Delivers line names are ticked with the report as their evidence;
/// nothing it does not name is ticked.
/// </summary>
[TestFixture]
public class TickDeliveredCriteriaTests
{
    private const string Table = "**Pipeline:** freeform\n| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n";

    private static readonly string Plan = TestProjectsFolder.ProjectText("P", body:
        "## Phase 1: Easy (Under way)\n\n### Objective 1.1: Plan (Under way)\n- [ ] One.\n- [ ] Two.\n- [x] Three.\n      Evidence: earlier\n\n" + Table);

    private string _text = Plan;

    private void Write(string project, Action<Project> change) => _text = new PlanText(project, _text).After(change);

    [Test]
    public void ADeliversLine_NamesCriteriaByObjectiveAndPlace()
    {
        DeliveredCriteria delivered = new DeliveredCriteria("# Report\n\n**Delivers:** 1.1.1, 1.1.3 and 4.10.2\n");

        Assert.That(delivered.Criteria, Is.EqualTo(new[] { new DeliveredCriterion("1.1", 1), new DeliveredCriterion("1.1", 3), new DeliveredCriterion("4.10", 2) }));
    }

    [TestCase("# Report\n\n> **Delivers:** 1.1.1, 1.1.3\n", TestName = "Quoted")]
    [TestCase("# Report\n\n- Delivers: 1.1.1, 1.1.3\n", TestName = "In a list")]
    [TestCase("# Report\n\n## Delivers\n\n- 1.1.1\n- 1.1.3\n\n## Summary\n\n1.1.2 is left.\n", TestName = "As a heading")]
    [TestCase("# Report\n**Delivers**: 1.1.1, 1.1.3\n", TestName = "Its colon outside the bold")]
    [TestCase("# Report\n\nDelivers: 1.1.1,\n1.1.3\n\n1.1.2 is left.\n", TestName = "Over two lines")]
    [TestCase("# Report\n\nDelivers: 1.1.1 and 1.1.3.\n", TestName = "Ended with a full stop")]
    [TestCase("# Report\n\n```\nDelivers: 1.1.2\n```\n\nDelivers: 1.1.1, 1.1.3\n", TestName = "After an example")]
    public void ADeliversLine_IsReadHoweverItIsWritten(string report)
    {
        Assert.That(new DeliveredCriteria(report).Criteria, Is.EqualTo(new[] { new DeliveredCriterion("1.1", 1), new DeliveredCriterion("1.1", 3) }));
    }

    [TestCase("Delivers: 1.1.2-4, 1.1.7")]
    [TestCase("Delivers: 1.1.2\u20134, 1.1.7")]
    [TestCase("Delivers: 1.1.2 to 1.1.4, 1.1.7")]
    public void ARange_NamesEachCriterionInIt(string report)
    {
        Assert.That(new DeliveredCriteria(report).Criteria.Select(criterion => criterion.Place), Is.EqualTo(new[] { 2, 3, 4, 7 }));
    }

    [TestCase("Delivers: 1.1.1, 1.1.2", false)]
    [TestCase("Delivers: none (part 1 of 4)", false)]
    [TestCase("Delivers: all of the brief", true)]
    [TestCase("Delivers: 1.1.1, 1.1.5-2", true)]
    [TestCase("Delivers: 1.1.1-101", true)]
    [TestCase("# Report\n\nIt built 1.1.1.", true)]
    public void AReport_SaysWhetherItsDeliversLineCanBeRead(string report, bool unreadable)
    {
        Assert.That(new DeliveredCriteria(report).IsUnreadable, Is.EqualTo(unreadable));
    }

    [Test]
    public void AReportWithNoDeliversLine_DeliversNothing()
    {
        Assert.That(new DeliveredCriteria("# Report\n\nIt built 1.1.1.\n").Criteria, Is.Empty);
    }

    [Test]
    public void AcceptingAReport_TicksWhatItNames_WithTheReportAsEvidence()
    {
        DeliveredTicks ticks = new TickDeliveredCriteria(Write).Accepted("p", "work/plan/REPORT.md", "Delivers: 1.1.1", new DateOnly(2026, 12, 4));
        ProjectObjective objective = ProjectFileReader.Read("p", _text).File!.Objectives[0];

        Assert.That(ticks.Ticked, Is.EqualTo(new[] { new DeliveredCriterion("1.1", 1) }));
        Assert.That(objective.Criteria.Select(criterion => criterion.IsTicked), Is.EqualTo(new[] { true, false, true }), "the second is not named");
        Assert.That(objective.Criteria[0].Evidence, Is.EqualTo("work/plan/REPORT.md, accepted 2026-12-04"));
    }

    [Test]
    public void ACriterionAlreadyTicked_KeepsItsEvidence_AndAnUnknownOneIsReportedNotTicked()
    {
        DeliveredTicks ticks = new TickDeliveredCriteria(Write).Accepted("p", "REPORT.md", "Delivers: 1.1.3, 1.1.9, 9.9.1", new DateOnly(2026, 12, 4));

        Assert.That(ticks.AlreadyTicked, Is.EqualTo(new[] { new DeliveredCriterion("1.1", 3) }));
        Assert.That(ticks.NotFound, Is.EqualTo(new[] { new DeliveredCriterion("1.1", 9), new DeliveredCriterion("9.9", 1) }));
        Assert.That(ProjectFileReader.Read("p", _text).File!.Objectives[0].Criteria[2].Evidence, Is.EqualTo("earlier"));
    }
}
