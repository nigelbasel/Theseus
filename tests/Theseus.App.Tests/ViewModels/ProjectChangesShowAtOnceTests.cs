using Theseus.App.ViewModels;
using Theseus.Model.Links;
using Theseus.Model.Persistence;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;
using static Theseus.Tests.Projects.ProjectViewFixtures;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// A command that changes a project shows the change before the files are read again, and a reading begun before the
/// change never puts the old state back. Here every reading is held until the test lets it land.
/// </summary>
[TestFixture]
public class ProjectChangesShowAtOnceTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    private readonly List<Action> _landings = [];
    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;

    private ShellViewModel Shell => _fixture.Shell;

    [SetUp]
    public void SetUp()
    {
        _landings.Clear();
        _fixture = new ShellFixture(Nine);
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

        Shell.OpenProject(OneProject);
        Shell.ReadOffThread = Hold;
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    [Test]
    public void AnAcceptedSpec_StopsWaitingAtOnce()
    {
        Shell.ConfirmAcceptSpec = (_, _) => true;

        Shell.AcceptSpec(Waiting());

        Assert.That(Shell.ProjectView!.WaitingSpecs, Is.Empty);
    }

    [Test]
    public void AcceptingASpecTwice_AsksAndRecordsOnce()
    {
        int asked = 0;
        Shell.ConfirmAcceptSpec = (_, _) => ++asked > 0;
        SpecAtGate spec = Waiting();

        Shell.AcceptSpec(spec);
        Shell.AcceptSpec(spec);

        Assert.That((asked, _fixture.Stores.Acceptances.Load().Count), Is.EqualTo((1, 1)));
    }

    [Test]
    public void AReadingBegunBeforeTheChange_DoesNotPutTheOldStateBack()
    {
        Shell.ConfirmAcceptSpec = (_, _) => true;
        SpecAtGate spec = Waiting();
        Shell.OpenProject(OneProject);
        Action[] begunBefore = [.. _landings];
        Assert.That(begunBefore, Is.Not.Empty);

        Shell.AcceptSpec(spec);

        foreach (Action landing in begunBefore)
        {
            landing();
        }

        Assert.That(Shell.ProjectView!.WaitingSpecs, Is.Empty);
    }

    [Test]
    public void AnEditToAProjectsFile_ShowsAtOnce()
    {
        Shell.ChangeProjectFromTool(OneProject, plan => plan.SetTitle("One", "One renamed"));
        _fixture.Dispatcher.RunAll();

        Assert.That(Shell.ProjectView!.Title, Does.Contain("renamed"));
    }

    [Test]
    public void APlanChangeFromAnObjectivesMenu_IsRecordedAsTheOwnersDecision()
    {
        Shell.PieceEvents = new PieceEvents(new JsonLinesLog<PieceEvent>(Path.Combine(_fixture.Folders.Data, "piece-events.jsonl")),
            new PieceIdBook(Path.Combine(_fixture.Folders.Data, "piece-ids.json"), () => "piece-1"), _ => null, _ => null, () => Nine, TimeZoneInfo.Utc);
        Shell.PlanAsks = new PlanAsks(() => null, (_, _, _) => 0);
        Shell.AskText = (_, _, _) => "it is done elsewhere";
        Shell.ReadOffThread = null;
        Shell.OpenProject(OneProject);
        Shell.ProjectView!.IsGroupedByObjectives = true;

        ObjectiveHeadingViewModel heading = Shell.ProjectView.AllObjectives.First(each => each.Objective?.Criteria.Count > 0);
        heading.MenuItems.Single(item => item.Label == "Remove a criterion…").Command.Execute(null);
        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.PieceEvents.Read().Count > 0;
        }, TimeSpan.FromSeconds(10)), Is.True, Shell.Notice);

        PieceEvent decided = Shell.PieceEvents.Read().Single();
        Assert.That((decided.Kind, decided.Project, decided.By), Is.EqualTo((PieceEventKind.Decision, OneProject, PieceEvent.Owner)));
        Assert.That(decided.Text, Does.Contain("it is done elsewhere"));
    }

    [Test]
    public void LeavingACardPausedTwice_IsToldToItsSessionOnce()
    {
        Shell.LeavePaused(ACard, Nine);
        Shell.LeavePaused(ACard, Nine);

        Assert.That(_fixture.Stores.OwnerEvents.TakeNew(ACard, Nine.AddMinutes(1)), Has.Count.EqualTo(1));
    }

    [Test]
    public void AHiddenProjectsFolder_LeavesNothingOldBehind_WhenPressedTwice()
    {
        _projects.Write($"broken/{ProjectFile.FileName}", "not a project");
        Shell.ReadOffThread = null;
        Shell.Reconcile.Run();
        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.ProjectReadingOf("broken") is not null;
        }, TimeSpan.FromSeconds(10)), Is.True);
        Shell.Reconcile.Run();
        ProjectCardViewModel broken = Shell.Board.ProjectCards.Single(card => card.Name == "broken");
        Shell.ReadOffThread = Hold;

        broken.HideCommand!.Execute(null);
        broken.HideCommand!.Execute(null);

        Assert.That(Shell.Board.ProjectCards.Select(card => card.Name), Does.Not.Contain("broken"));
        Assert.That(_fixture.Settings.Settings.HiddenProjectFolders, Is.EqualTo(new[] { "broken" }));
    }

    [Test]
    public void TheHoldoutFoldersInForce_AreWrittenInTheShellsOwnDataFolder()
    {
        Assert.That(File.Exists(Path.Combine(_fixture.Folders.Data, HoldoutFolderFile.FileName)), Is.True);
    }

    [Test]
    public void FoldersAlreadyInTheGuardsList_AreNotReadAgainOnTheWindowsThread()
    {
        Shell.OpenProject(OneProject);
        Action landing = _landings[^1];
        File.Delete(_fixture.Folders.HoldoutList);

        landing();
        _fixture.Dispatcher.RunAll();

        Assert.That(File.Exists(_fixture.Folders.HoldoutList), Is.False, "the reading had already found them there");
    }

    [Test]
    public void AFolderNotYetInTheGuardsList_IsInItOnceTheReadingLands()
    {
        File.Delete(_fixture.Folders.HoldoutList);
        Shell.OpenProject(OneProject);

        _landings[^1]();
        _fixture.Dispatcher.RunAll();

        Assert.That(HoldoutFolderFile.Read(_fixture.Folders.HoldoutList), Is.Not.Empty);
    }

    [Test]
    public void TheGuardsList_AndItsBackup_BothDamaged_IsListedAgain_AndTheOwnerTold()
    {
        File.WriteAllText(_fixture.Folders.HoldoutList, "{ not json");
        File.WriteAllText(_fixture.Folders.HoldoutList + ".bak", "{ not json");
        Shell.OpenProject(OneProject);

        _landings[^1]();

        Assert.That(HoldoutFolderFile.Read(_fixture.Folders.HoldoutList), Is.Not.Null.And.Not.Empty);
        Assert.That(_fixture.Health.Problems.Select(problem => problem.Kind), Is.EqualTo(new[] { StoreProblemKind.EntriesLost }));
        Assert.That(_fixture.Health.Problems.Single().Detail, Does.Contain(_fixture.Folders.HoldoutList + HoldoutFolderFile.DamagedCopy + 1));
    }

    [Test]
    public void AFolderTheGuardsListHeldInThisRun_IsKept_WhenTheListIsDamaged()
    {
        HoldoutFolderEntry earlier = new("earlier", @"C:\guarded\earlier", HoldoutSource.Chosen);
        HoldoutFolderFile.Write(_fixture.Folders.HoldoutList, [.. HoldoutFolderFile.Read(_fixture.Folders.HoldoutList)!, earlier]);
        Shell.OpenProject(OneProject);
        _landings[^1]();
        File.WriteAllText(_fixture.Folders.HoldoutList, "{ not json");
        File.Delete(_fixture.Folders.HoldoutList + ".bak");
        Shell.OpenProject(OneProject);

        _landings[^1]();

        Assert.That(HoldoutFolderFile.Read(_fixture.Folders.HoldoutList), Does.Contain(earlier));
    }

    [Test]
    public void ADamagedCopyStillThereAtStartUp_IsToldToTheOwnerAgain()
    {
        string[] copies = [.. new[] { 1, 3 }.Select(copy => _fixture.Folders.HoldoutList + HoldoutFolderFile.DamagedCopy + copy)];
        Array.ForEach(copies, copy => File.WriteAllText(copy, "{ not json"));
        StoreHealth health = new();

        _ = new ShellStores(_fixture.Folders, new DataFiles(_fixture.Folders.Data), _fixture.Clock, health, _fixture.Stores.Projects,
            _fixture.Stores.ProjectFolder, _fixture.Stores.Method, new NoTools());

        Assert.That(health.Problems.Select(problem => problem.Kind), Is.EqualTo(new[] { StoreProblemKind.EntriesLost }));
        Assert.That(health.Problems.Single().Detail, Does.Contain(copies[0]).And.Contain(copies[1]));
    }

    private SpecAtGate Waiting() => Shell.ProjectView!.WaitingSpecs.Single();

    // The reading is made now, as it was before whatever the test does next, and lands when the test says.
    private Task<Action> Hold(BusyScope shown, Func<Action> read)
    {
        Action apply = read();
        TaskCompletionSource<Action> landing = new();
        _landings.Add(() => landing.SetResult(apply));

        return landing.Task;
    }
}
