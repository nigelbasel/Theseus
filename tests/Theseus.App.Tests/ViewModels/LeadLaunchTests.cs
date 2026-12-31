using Theseus.App.Services;
using Theseus.Launcher;
using Theseus.Model.Abstractions;
using Theseus.Model.Domain;
using Theseus.Model.Launching;
using Theseus.Model.Projects;
using Theseus.Model.Running;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>What a start gives a session, in a tab or headless: whether it leads its project, and the plugin Theseus carries.</summary>
[TestFixture]
public class LeadLaunchTests
{
    private const string Project = "a-project";
    private const string Plugin = @"C:\theseus\agentic-factory";

    private const string TwoCards =
        "## Phase 0: Start\n\n### Objective 0.1: Something\n- [ ] A criterion.\n\n**Pipeline:** feature\n"
        + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n| first | first | owner/first | a-repo |\n| second | second | owner/second | a-repo |\n";

    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 28, 9, 0, 0, TimeSpan.Zero));
        _projects = TestProjectsFolder.Create();
        _fixture.Card("first");
        _fixture.Card("second");
        _projects.Write($"{Project}/{ProjectFile.FileName}", TestProjectsFolder.ProjectText("A project", body: TwoCards));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
        _fixture.Launcher.PluginDirectory = () => Plugin;
        _fixture.Shell.Reconcile.Run();

        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return _fixture.Shell.Board.Card("second")?.Workstream.Project == Project;
        }, TimeSpan.FromSeconds(10)), Is.True, "the cards were never placed in the project");
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    [Test]
    public void OnlyTheLeadsTab_IsToldItLeads_AndEveryTabGetsThePlugin()
    {
        LaunchSpec lead = InATab("first");
        LaunchSpec other = InATab("second");

        Assert.Multiple(() =>
        {
            Assert.That(lead.Environment.GetValueOrDefault(SessionEnvironment.LeadVariable), Is.EqualTo(SessionEnvironment.LeadValue));
            Assert.That(other.Environment, Does.Not.ContainKey(SessionEnvironment.LeadVariable));
            Assert.That((lead.PluginDirectory, other.PluginDirectory), Is.EqualTo((Plugin, Plugin)));
        });
    }

    [Test]
    public void ALeadChangedInProjectProperties_IsToldAtItsNextStart_AndTheOldOneNoLongerIs()
    {
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectLeads = new Dictionary<string, string> { [Project] = "second" } };

        Assert.That(InATab("second").Environment, Does.ContainKey(SessionEnvironment.LeadVariable));
        Assert.That(InATab("first").Environment, Does.Not.ContainKey(SessionEnvironment.LeadVariable));
    }

    [Test]
    public void AHeadlessLead_IsToldItLeads_AndGetsThePlugin()
    {
        List<ProcessStartRequest> started = [];
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectRunModes = new Dictionary<string, RunMode> { [Project] = RunMode.Headless } };
        _fixture.Launcher.Headless = new HeadlessRunner(new RunLedger(Path.Combine(_fixture.Folders.Data, "ledger.jsonl")), _fixture.Settings.Read, _fixture.Clock,
            (request, _, _) =>
            {
                started.Add(request);

                throw new InvalidOperationException("no process is started");
            }, Path.Combine(_fixture.Folders.Data, "runs"))
        {
            InBackground = work => work(),
        };

        _fixture.Launcher.Launch(_fixture.Shell.Board.Card("first")!.Workstream);

        ProcessStartRequest request = started.Single();
        List<string> arguments = [.. request.Arguments];
        Assert.That(request.Environment.GetValueOrDefault(SessionEnvironment.LeadVariable), Is.EqualTo(SessionEnvironment.LeadValue));
        Assert.That(arguments[arguments.IndexOf("--plugin-dir") + 1], Is.EqualTo(Plugin));
    }

    // Redeems the start's ticket as the tab's own launcher does.
    private LaunchSpec InATab(string key)
    {
        _fixture.Launcher.Launch(_fixture.Shell.Board.Card(key)!.Workstream);
        string[] arguments = [.. _fixture.Processes.Started.Last().Arguments];
        using LauncherPipeClient tab = LauncherPipeClient.Connect(arguments[Array.IndexOf(arguments, "--pipe") + 1], TimeSpan.FromSeconds(10));

        return tab.Redeem(arguments[Array.IndexOf(arguments, "--ticket") + 1], Environment.ProcessId)
               ?? throw new AssertionException($"{key}'s tab was given nothing to run");
    }
}
