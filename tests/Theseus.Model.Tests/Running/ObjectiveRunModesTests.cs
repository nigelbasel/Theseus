using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Running;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Running;

[TestFixture]
public class ObjectiveRunModesTests
{
    private const string Project = "proj";

    private const string Text = """
        # Proj

        **Kit:** method-v0.2
        **Primary branch:** none (no code)

        ## Objective

        A project.

        ## Acceptance criteria

        - [ ] It works.

        ## Repos

        | Repo | Role | Autonomy |
        |---|---|---|
        | local/proj (`C:\proj`) | home | L0 |

        ## Phase 0: Specify

        **Exit gate:** the owner.

        ### Objective 0.1: Headless runner check

        - [ ] The check has run.

        **Pipeline:** freeform
        | Workstream | Slug | Branch | Repos |
        |---|---|---|---|
        | check-one | check-one | none (no code) | read-only |

        ## Decisions

        | Date | Decision | By |
        |---|---|---|
        | 2026-12-09 | A decision | Owner |
        """;

    private MemorySettingsStore _settings = null!;
    private ObjectiveRunModes _modes = null!;
    private ProjectObjective _objective = null!;

    [SetUp]
    public void SetUp()
    {
        ProjectFileReading reading = ProjectFileReader.Read(Project, Text);
        _objective = reading.File!.Objectives[0];
        _settings = new MemorySettingsStore();
        _modes = new ObjectiveRunModes(_settings, key => key == "check-one" ? new ProjectMember(Project, "check-one") : null,
            name => name == Project ? reading : null);
    }

    private static Workstream Card(string key, RunMode? own = null) =>
        new(key, "Card", "#208DD7", false, @"C:\work", [], "Carry on.", 0, "New", false, false, false, null, [], null,
            DateTimeOffset.UnixEpoch)
        {
            RunMode = own,
            Project = Project,
        };

    [Test]
    public void ACardOfAnObjectiveNotSwitched_RunsInATab()
    {
        Assert.That(_modes.For(Card("check-one")), Is.EqualTo(RunMode.Tab));
    }

    [Test]
    public void ACardOfAHeadlessObjective_RunsHeadless()
    {
        _modes.Toggle(Project, _objective);

        Assert.That(_modes.For(Card("check-one")), Is.EqualTo(RunMode.Headless));
    }

    [Test]
    public void ACardInNoObjective_IsNotMadeHeadlessByAnother()
    {
        _modes.Toggle(Project, _objective);

        Assert.That(_modes.For(Card("elsewhere")), Is.EqualTo(RunMode.Tab));
    }

    [Test]
    public void ACardsOwnMode_StillComesFirst()
    {
        _modes.Toggle(Project, _objective);

        Assert.That(_modes.For(Card("check-one", RunMode.Tab)), Is.EqualTo(RunMode.Tab));
    }

    [Test]
    public void ToggledTwice_TheObjectiveIsOffAndNothingIsLeftInTheSettings()
    {
        bool first = _modes.Toggle(Project, _objective);
        bool second = _modes.Toggle(Project, _objective);

        Assert.That((first, second, _modes.RunsHeadless(Project, _objective)), Is.EqualTo((true, false, false)));
        Assert.That(_settings.Settings.HeadlessObjectives, Is.Empty);
    }
}
