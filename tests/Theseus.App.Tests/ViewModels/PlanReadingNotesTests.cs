using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

[TestFixture]
public class PlanReadingNotesTests
{
    private const string Notes = "## How to read this plan\n\nReplanned step by step.\n\n- **Top to bottom is the order of work.**";

    private static readonly string Plan = TestProjectsFolder.ProjectText("P", body: Notes
        + "\n\n## Phase 1: Foundations (Under way)\n\n### Objective 1.1: The kit (Under way)\n\n- [ ] One.\n- [ ] Two.\n\n**Pipeline:** freeform\n\n"
        + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n\n## Phase 2: The factory (Later)\n");

    private TestProjectsFolder _folder = null!;

    [SetUp]
    public void SetUp() => _folder = TestProjectsFolder.Create();

    [TearDown]
    public void TearDown() => _folder.Dispose();

    [Test]
    public void TheProjectView_StartsAtPhaseOne_WithNoPhaseForTheNotes() =>
        Assert.That(HeadingsOf(Plan), Is.EqualTo(new[]
        {
            "Phase 1: Foundations · Under way · 0 of 1 done", "Phase 2: The factory · Later · no objectives yet",
        }));

    [Test]
    public void APlanTheseusHasWritten_KeepsTheNotes_AndShowsTheSamePhases()
    {
        string written = new PlanText("p", Plan).After(project => project.TickCriterion("1.1", 0, "One.", true, "REPORT.md").OrRefuse());

        Assert.That(written, Does.Contain("- [x] One.").And.Contain(Notes));
        Assert.That(HeadingsOf(written), Is.EqualTo(HeadingsOf(Plan)));
    }

    [Test]
    public void ThePhaseStrip_HasNoCellForTheNotes()
    {
        ProjectFileReading reading = ProjectFileReader.Read("p", Plan);

        Assert.That(new ProjectViews(_folder).Of(reading, []).PhaseStrip.Select(cell => cell.Phase.Number), Is.EqualTo(new[] { 1, 2 }));
    }

    private IReadOnlyList<string> HeadingsOf(string plan)
    {
        ProjectViewModel view = new ProjectViews(_folder).Of(ProjectFileReader.Read("p", plan), []);
        view.IsGroupedByObjectives = true;

        return [.. view.ShownPhases.Select(phase => phase.Heading)];
    }
}
