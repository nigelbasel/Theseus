using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// The plan's reading notes are a section of their own: the project view's first phase is phase 1, with no empty phase
/// for the notes, before and after Theseus writes the plan.
/// </summary>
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

    private IReadOnlyList<string> HeadingsOf(string plan)
    {
        ProjectViewModel view = new ProjectViews(_folder).Of(ProjectFileReader.Read("p", plan), []);
        view.IsGroupedByObjectives = true;

        return [.. view.ShownPhases.Select(phase => phase.Heading)];
    }
}
