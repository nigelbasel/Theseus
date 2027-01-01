using Theseus.App.ViewModels;
using Theseus.Model.Abstractions;
using Theseus.Model.Board;
using Theseus.Model.Domain;
using Theseus.Model.Proposals;
using Theseus.Tests.Projects;
using static Theseus.Tests.Projects.ProjectViewFixtures;

namespace Theseus.Tests.ViewModels;

/// <summary>What the shell does with New workstream while its last card is still being made.</summary>
[TestFixture]
public class NewWorkstreamWhileOneIsMadeTests
{
    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;
    private TaskCompletionSource _written = null!;

    private ShellViewModel Shell => _fixture.Shell;

    [SetUp]
    public void SetUp()
    {
        _written = new TaskCompletionSource();
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero));
        _projects = TestProjectsFolder.Create();
        _fixture.Card(ACard);
        WriteOne(_projects, "feature", Files("research.md", "spec.md"));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
        Shell.Reconcile.Run();

        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.Board.Card(ACard)?.Workstream.Project == OneProject;
        }, TimeSpan.FromSeconds(10)), Is.True, "the card was never placed in the project");
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    [Test]
    public void ACardMadeFromAProjectsTab_IsOfferedThatProject_ThoughTheTabIsClosedMeanwhile()
    {
        List<string?> offered = [];
        Shell.AskAddToProject = (_, _, project) =>
        {
            offered.Add(project);

            return null;
        };
        Shell.OpenProject(OneProject);
        Task making = CreateSlowly("Contact forms");

        Shell.CloseProjectCommand.Execute(null);
        Finish(making);

        Assert.That(offered, Is.EqualTo(new[] { OneProject }));
    }

    [Test]
    public void New_SaysACardIsBeingMade_AndIsOfferedAgainOnceItIs()
    {
        Task making = CreateSlowly("Contact forms");
        Shell.NewInContextCommand.CanExecute(null);
        string? meanwhile = Shell.NewInContextCommand.WhyNot;
        bool follows = Shell.SpawnFollowOnCommand.CanExecute(Shell.Board.Card(ACard));
        (bool New, bool FollowOn) offered = (false, false);
        Shell.NewInContextCommand.CanExecuteChanged += (_, _) => offered.New = Shell.NewInContextCommand.CanExecute(null);
        Shell.SpawnFollowOnCommand.CanExecuteChanged += (_, _) => offered.FollowOn = Shell.SpawnFollowOnCommand.CanExecute(Shell.Board.Card(ACard));

        Finish(making);

        Assert.That((meanwhile, follows, offered), Is.EqualTo(("The last new workstream is still being made", false, (true, true))));
    }

    [Test]
    public void AProposalWhoseNameIsTakenAtThatMoment_IsRefused_AndWritesNothing()
    {
        SessionPlan theirs = new(1, "Cache spike", "#208DD7", Path.GetTempPath(), [], null, "2026-12-30T09:00:00", "Theirs.");
        TakenAsItIsWritten plans = new(_fixture.Plans, theirs);
        List<NewWorkstream> made = [];
        NewWorkstreamViewModel composer = new(plans, new TabColourAllocator(), () => ["New"], () => [], made.Add, () => [], () => "briefs");
        WorkstreamProposal proposal = new("pr-1", ProposalStatus.Pending, ACard, "session",
            new ProposalRequest("Cache spike", @"C:\work\BRIEF.md", true, null, "It works.", [], null), [], _fixture.Clock.UtcNow);

        ProposalApproval approval = composer.FromProposal(Shell.Board.Card(ACard)!.Workstream, proposal, startNow: false)()();

        Assert.That((approval.Refusal, made.Count, _fixture.Plans.TryRead("cache-spike")!.Prompt),
            Is.EqualTo(("Another card took the name cache-spike at the same moment. Try again.", 0, "Theirs.")));
    }

    private Task CreateSlowly(string title)
    {
        Shell.ReadOffThread = async (_, read) =>
        {
            Action apply = read();
            await _written.Task;

            return apply;
        };
        Shell.NewInContextCommand.Execute(null);
        Shell.NewWorkstream.Title = title;
        Shell.NewWorkstream.WorkingDirectory = _projects.Folder;
        Shell.NewWorkstream.Prompt = "Build it.";

        return Shell.NewWorkstream.CreateCommand.ExecuteAsync(null);
    }

    private void Finish(Task making)
    {
        _written.SetResult();
        making.GetAwaiter().GetResult();
    }

    private sealed class TakenAsItIsWritten(ISessionPlanFiles inner, SessionPlan theirs) : ISessionPlanFiles
    {
        public IReadOnlyList<string> Keys() => inner.Keys();

        public string PathFor(string key) => inner.PathFor(key);

        public SessionPlan? TryRead(string key) => inner.TryRead(key);

        public void Write(string key, SessionPlan plan) => inner.Write(key, plan);

        public bool TryAdd(string key, SessionPlan plan)
        {
            inner.Write(key, theirs);

            return inner.TryAdd(key, plan);
        }

        public void Update(string key, Func<SessionPlan, SessionPlan> change) => inner.Update(key, change);

        public Exception? UpdateOrKeep(string key, Func<SessionPlan, SessionPlan> change) => inner.UpdateOrKeep(key, change);

        public void Delete(string key) => inner.Delete(key);
    }
}
