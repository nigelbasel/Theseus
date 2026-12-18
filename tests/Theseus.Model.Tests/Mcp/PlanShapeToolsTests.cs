using System.Text.Json.Nodes;
using Theseus.Infrastructure.Persistence.Projects;
using Theseus.Model.Mcp;
using Theseus.Model.Projects;
using Theseus.Model.Running;
using Theseus.Model.Sessions;
using Theseus.Tests.Projects;

namespace Theseus.Tests.Mcp;

/// <summary>
/// The tools that reshape the plan, against a project file in a test folder: each makes its change through the project's
/// use case, renumbers what follows, writes a decision row, and refuses with the project's reason.
/// </summary>
[TestFixture]
public sealed class PlanShapeToolsTests
{
    private const string Project = "p";

    private static readonly DateTimeOffset Now = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    private TestProjectsFolder _folder = null!;
    private ProjectTools _tools = null!;
    private McpSession _session = null!;

    private static string Text =>
        TestProjectsFolder.ProjectText("P", body: "## Acceptance criteria\n\n- [ ] Overall.\n\n## Phase 0: Start\n\n"
            + "### Objective 0.1: Build it\n- [ ] One.\n- [x] Two.\n  Evidence: see 0.3\n\n**Pipeline:** feature\n"
            + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n| card | build-it | owner/build-it | r |\n\n"
            + "### Objective 0.2: Spare\n[criteria to be written]\n\n**Pipeline:** feature\n"
            + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n\n"
            + "### Objective 0.3: Polish\n- [ ] Shines.\n\n**Pipeline:** feature\n"
            + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n\n"
            + "## Phase 1: Grow\n\n"
            + "### Objective 1.1: Lessons\n- [ ] Lessons kept.\n- [ ] Shines.\n\n**Pipeline:** freeform\n"
            + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n");

    private ProjectFileReading? ReadingOf(string name) =>
        new ProjectFilesOnDisk().ReadAll(_folder.Folder).SingleOrDefault(reading => reading.Name == name);

    private ProjectFileReading WriteDirectly(string project, Action<Theseus.Model.Projects.Project> change) =>
        new ProjectFilesOnDisk().Change(ReadingOf(project) ?? throw new ProjectEditRefusedException($"{project} does not read"), change);

    [SetUp]
    public void SetUp()
    {
        _folder = TestProjectsFolder.Create();
        _folder.Write($"{Project}/project.md", Text);
        _session = new McpSession("s1", "card", "Card");
        _tools = new ProjectTools(key => ProjectMembers.From(new ProjectFilesOnDisk().ReadAll(_folder.Folder)).Of(key),
            ReadingOf, new StageReportBook(Path.Combine(_folder.Folder, "stage-skips.json")), () => Now, TimeZoneInfo.Utc,
            (project, edit) => Task.FromResult(WriteDirectly(project, edit)));
    }

    [TearDown]
    public void TearDown() => _folder.Dispose();

    private ProjectToolOutcome Call(string tool, JsonObject arguments) => _tools.Call(tool, _session, arguments);

    private ProjectFile File() => ProjectViewFixtures.Read(_folder, Project).File!;

    private string OnDisk => System.IO.File.ReadAllText(_folder.Home(Project) + "/project.md");

    private string Numbered() => string.Join(", ", File().Objectives.Select(each => $"{each.Number} {each.Title}"));

    [Test]
    public void MoveObjective_MovesItToAnotherPhase_RenumbersWhatFollows_AndWritesTheDecisionRow()
    {
        ProjectToolOutcome outcome = Call("move_objective", new JsonObject { ["objective"] = "0.2", ["title"] = "Spare", ["phase"] = 1, ["after"] = "1.1" });

        Assert.That((outcome.IsError, Numbered()), Is.EqualTo((false, "0.1 Build it, 0.2 Polish, 1.1 Lessons, 1.2 Spare")), outcome.Text);
        Assert.That(OnDisk, Does.Contain("| 2026-12-15 | Moved objective 'Spare' from phase 0, Start, after 'Build it', to phase 1, Grow, "
            + "after 'Lessons'; renumbered 0.2 to 1.2, 0.3 to 0.2 | card |"));
    }

    [Test]
    public void MoveObjective_MovesTheReferencesTheseusWrote_WithTheObjective()
    {
        Call("move_objective", new JsonObject { ["objective"] = "0.2", ["title"] = "Spare", ["phase"] = 1 });

        Assert.That(File().Objectives[0].Criteria[1].Evidence, Is.EqualTo("see 0.2"));
    }

    [Test]
    public void MoveObjective_ToStart_PutsItFirst()
    {
        Call("move_objective", new JsonObject { ["objective"] = "1.1", ["title"] = "Lessons", ["phase"] = 0, ["after"] = "start" });

        Assert.That(Numbered(), Is.EqualTo("0.1 Lessons, 0.2 Build it, 0.3 Spare, 0.4 Polish"));
    }

    [Test]
    public void MoveCriterion_MovesItWithItsTick_AndNamesBothPlaces()
    {
        ProjectToolOutcome outcome = Call("move_criterion", new JsonObject { ["objective"] = "0.1", ["criterion"] = 2, ["text"] = "Two.", ["into"] = "0.2" });
        ProjectCriterion moved = File().Objectives[1].Criteria.Single();

        Assert.That((moved.Text, moved.IsTicked, File().Objectives[0].Criteria.Count), Is.EqualTo(("Two.", true, 1)), outcome.Text);
        Assert.That(outcome.Text, Is.EqualTo("Done, and recorded as a decision: Moved criterion 'Two.', met, with its evidence, "
            + "from objective 'Build it' in phase 0, Start to objective 'Spare' in phase 0, Start."));
    }

    [Test]
    public void MergeCriterion_LeavesOneOfTheTwo()
    {
        Call("merge_criterion", new JsonObject
        {
            ["objective"] = "1.1", ["criterion"] = 2, ["text"] = "Shines.", ["into"] = "0.3", ["into_criterion"] = 1, ["into_text"] = "Shines.",
        });

        Assert.That((File().Objectives[3].Criteria.Count, File().Objectives[2].Criteria.Count), Is.EqualTo((1, 1)));
    }

    [Test]
    public void RemoveCriterion_TakesItOut_AndKeepsWhyInTheDecisionRow()
    {
        Call("remove_criterion", new JsonObject { ["objective"] = "1.1", ["criterion"] = 2, ["text"] = "Shines.", ["why"] = "Polish has it" });

        Assert.That(OnDisk, Does.Contain("| 2026-12-15 | Removed criterion 'Shines.' from objective 'Lessons' in phase 1, Grow: Polish has it | card |"));
    }

    [Test]
    public void RemoveObjective_RemovesAnEmptyOne_AndClosesTheGap()
    {
        ProjectToolOutcome outcome = Call("remove_objective", new JsonObject { ["objective"] = "0.2", ["title"] = "Spare" });

        Assert.That((outcome.IsError, Numbered()), Is.EqualTo((false, "0.1 Build it, 0.2 Polish, 1.1 Lessons")), outcome.Text);
    }

    [Test]
    public void RemoveObjective_RefusesOneWithCards_SayingWhatToDoFirst_AndWritesNothing()
    {
        ProjectToolOutcome outcome = Call("remove_objective", new JsonObject { ["objective"] = "0.1", ["title"] = "Build it" });

        Assert.That(outcome, Is.EqualTo(ProjectToolOutcome.Refused(
            "Refused: objective 0.1 has cards, so it is not empty: move or remove its cards first.")));
        Assert.That(OnDisk, Is.EqualTo(Text));
    }

    [Test]
    public void MergeObjectives_GivesItsCriteriaToTheOther_AndClosesItsPlace()
    {
        Call("merge_objectives", new JsonObject { ["objective"] = "0.3", ["title"] = "Polish", ["into"] = "1.1", ["into_title"] = "Lessons" });

        Assert.That((Numbered(), string.Join(" ", File().Objectives[2].Criteria.Select(each => each.Text))),
            Is.EqualTo(("0.1 Build it, 0.2 Spare, 1.1 Lessons", "Lessons kept. Shines.")));
    }

    [Test]
    public void AToolWithoutWhatItNeeds_SaysWhatItNeeds()
    {
        Assert.That(Call("move_objective", new JsonObject { ["objective"] = "0.2" }), Is.EqualTo(ProjectToolOutcome.Refused(
            "move_objective needs the objective's number, its title as the plan has it, and the phase it goes to.")));
    }

    [Test]
    public void EveryShapeTool_HasAnExampleAndSaysNeverToEditTheFileByHand()
    {
        Assert.That(new PlanShapeToolList().Definitions.Select(tool => tool["description"]!.GetValue<string>()),
            Has.All.Contain("Example: {").And.All.Contain("never edit project.md by hand"));
    }

    [Test]
    public void EveryPlanShapeTool_IsOffered_AsksThePersonInTheTab_AndCountsAsProgress()
    {
        Assert.Multiple(() =>
        {
            Assert.That(TheseusMcp.ToolNames, Is.SupersetOf(PlanShapeTools.Names));
            Assert.That(TheseusMcp.PreApproved, Has.None.AnyOf([.. PlanShapeTools.Names]));
            Assert.That(RunProgress.RecordTools, Is.SupersetOf(PlanShapeTools.Names));
        });
    }
}
