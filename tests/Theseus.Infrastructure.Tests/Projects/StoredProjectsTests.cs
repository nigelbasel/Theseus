using NUnit.Framework;
using Theseus.Infrastructure.Persistence.Migrations;
using Theseus.Infrastructure.Persistence.Projects;
using Theseus.Model.Persistence;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;
using Theseus.Model.Projects.UseCases;
using Theseus.Tests.Architecture;

namespace Theseus.Tests.Projects;

[TestFixture]
public sealed class StoredProjectsTests
{
    private const string Shop = "shop";

    private TestProjectsFolder _projects = null!;
    private string _data = null!;
    private DateTimeOffset _now;

    [SetUp]
    public void SetUp()
    {
        _projects = TestProjectsFolder.Create();
        _data = Directory.CreateTempSubdirectory("theseus-data").FullName;
        _now = new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);
        _projects.Write($"{Shop}/project.md", Text());
    }

    [TearDown]
    public void TearDown()
    {
        _projects.Dispose();
        Directory.Delete(_data, recursive: true);
    }

    private static string Text(string state = " (Under way)") => TestProjectsFolder.ProjectText("Shop", body:
        $"## Phase 0: Start\n\n### Objective 0.1: Sell{state}\n- [ ] It sells\n\n**Pipeline:** feature\n"
        + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n| seller | seller | none | shop |\n");

    private string Copies => Path.Combine(_data, "projects");

    private string FilePath => Path.Combine(_projects.Home(Shop), ProjectFile.FileName);

    private string OnDisk => File.ReadAllText(FilePath);

    // Each is a Theseus started afresh over the same data folder.
    private IProjectRepository Repository() => new ProjectDocumentRepository(new DataFiles(_data), new StoreHealth());

    private ProjectIntake Intake(IProjectRepository repository) => new(repository, new ProjectFileImport(Copies, () => _now));

    private StoredProjects Projects(IProjectRepository? repository = null)
    {
        repository ??= Repository();

        return new StoredProjects(repository, Intake(repository), new ProjectFileExport(Copies, () => _now), () => _now);
    }

    private ProjectFileReading Read(StoredProjects projects) => projects.ReadAll(_projects.Folder).Single(reading => reading.Name == Shop);

    [Test]
    public void AProjectNotSeenBefore_IsBroughtIn_AndItsOriginalKept()
    {
        string original = OnDisk;

        ProjectFileReading reading = Read(Projects());

        Assert.Multiple(() =>
        {
            Assert.That(reading.IsReadable, Is.True);
            Assert.That(reading.Folder, Is.EqualTo(_projects.Home(Shop)));
            Assert.That(reading.Artefacts.Keys, Is.EqualTo(new[] { "seller" }));
            Assert.That(File.ReadAllText(Directory.GetFiles(Copies, "*.imported.md").Single()), Is.EqualTo(original));
            Assert.That(Directory.GetFiles(Copies, "*.outside-*"), Is.Empty);
            Assert.That(OnDisk, Does.Contain("### Objective 0.1: Sell (Next)").And.Contain("<!-- Written by Theseus"));
        });
    }

    [Test]
    public void AChange_IsKept_AndWrittenOut_AndThereAfterARestart()
    {
        StoredProjects projects = Projects();

        ProjectFileReading changed = projects.Change(Read(projects), project =>
        {
            project.MadeBy("seller");
            project.TickCriterion("0.1", 0, "It sells", true, "PR 1").OrRefuse();
        });

        Assert.Multiple(() =>
        {
            Assert.That(changed.File!.Objectives[0].State, Is.EqualTo(PlanState.Done));
            Assert.That(OnDisk, Does.Contain("- [x] It sells\n      Evidence: PR 1"));
            Assert.That(Read(Projects()).Text, Is.EqualTo(changed.Text));
            Assert.That(History().Last(), Is.EqualTo(new HistoryEntry(_now, "seller", ProjectChangeKind.CriterionMet, "0.1 #1")));
        });
    }

    [TestCase("# Report\n\nWhat it did.\n\n## Delivers\n\n- 0.1.1\n", true)]
    [TestCase("# Report\n\nDelivers: all of it\n", false)]
    public void AnAcceptedReport_TicksWhatItDelivered_InTheStore(string report, bool ticked)
    {
        StoredProjects projects = Projects();
        ProjectFileReading reading = Read(projects);

        new AcceptReport((_, change) => projects.Change(reading, change)).Accepted(Shop, "0.1", "REPORT.md", report, new DateOnly(2026, 12, 11));

        ProjectCriterion criterion = Read(Projects()).File!.Objectives[0].Criteria[0];
        Assert.That((criterion.IsTicked, criterion.Evidence), Is.EqualTo((ticked, ticked ? "REPORT.md, accepted 2026-12-11" : null)));
    }

    [Test]
    public void ARefusedChange_ChangesNothing()
    {
        StoredProjects projects = Projects();
        ProjectFileReading reading = Read(projects);

        Assert.Throws<ProjectEditRefusedException>(() => projects.Change(reading, project =>
        {
            project.RecordDecision(new DateOnly(2026, 1, 1), "Half done", "owner");
            project.RemoveMember("nobody");
        }));
        Assert.That(Read(projects).Text, Is.EqualTo(reading.Text));
    }

    [Test]
    public void AChangeThatCannotBeSaved_IsRefused_AndNotShown()
    {
        StoredProjects projects = Projects();
        ProjectFileReading reading = Read(projects);
        string plan = Directory.GetFiles(Copies, "*.json").Single();

        using (new FileStream(plan, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Throws<ProjectEditRefusedException>(() => projects.Change(reading, project => project.RecordDecision(new DateOnly(2026, 1, 1), "x", "owner")));
        }

        Assert.That(Read(projects).Text, Is.EqualTo(reading.Text));
    }

    [Test]
    public void AChangeThatChangesNothing_SavesNothing()
    {
        StoredProjects projects = Projects();
        ProjectFileReading reading = Read(projects);

        Assert.That(projects.Change(reading, _ => { }), Is.SameAs(reading));
    }

    [Test]
    public void AFileChangedOutsideTheseus_IsKeptAside_WrittenBack_AndSaidInTheHistory()
    {
        ProjectFileReading before = Read(Projects());
        File.WriteAllText(FilePath, OnDisk.Replace("- [ ] It sells", "- [x] It sells", StringComparison.Ordinal));

        ProjectFileReading after = Read(Projects());

        Assert.Multiple(() =>
        {
            Assert.That(after.Text, Is.EqualTo(before.Text));
            Assert.That(OnDisk, Does.Contain("- [ ] It sells"));
            Assert.That(File.ReadAllText(Directory.GetFiles(Copies, "*.outside-*").Single()), Does.Contain("- [x] It sells"));
            Assert.That(History().Last().Kind, Is.EqualTo(ProjectChangeKind.ChangedOutside));
        });
    }

    [Test]
    public void OnlyTheLastTenOutsideCopies_AreKept()
    {
        StoredProjects projects = Projects();
        Read(projects);

        for (int time = 0; time < 12; time++)
        {
            _now = _now.AddSeconds(1);
            File.AppendAllText(FilePath, $"{time}\n");
            Read(projects);
        }

        Assert.That(Directory.GetFiles(Copies, "*.outside-*"), Has.Length.EqualTo(10));
    }

    [Test]
    public void AFileDeletedOutsideTheseus_IsWrittenBack()
    {
        StoredProjects projects = Projects();
        ProjectFileReading reading = Read(projects);
        File.Delete(FilePath);

        Assert.That(Read(projects).Text, Is.EqualTo(reading.Text));
        Assert.That(File.Exists(FilePath), Is.True);
    }

    [Test]
    public void AFileWhoseLineEndingsChanged_IsNotAChange()
    {
        Read(Projects());
        File.WriteAllText(FilePath, OnDisk.Replace("\n", "\r\n", StringComparison.Ordinal));

        Read(Projects());

        Assert.That(Directory.GetFiles(Copies, "*.outside-*"), Is.Empty);
    }

    [Test]
    public void AReadWithNothingChanged_WritesNothing()
    {
        StoredProjects projects = Projects();
        Read(projects);
        DateTime written = File.GetLastWriteTimeUtc(FilePath);

        Read(projects);

        Assert.That(File.GetLastWriteTimeUtc(FilePath), Is.EqualTo(written));
        Assert.That(History(), Has.Count.EqualTo(1));
    }

    [Test]
    public void AFileThatDoesNotRead_IsNotMoved_AndIsLeftAlone_AndMovesOnceItReads()
    {
        File.WriteAllText(FilePath, "no title\n");
        StoredProjects projects = Projects();

        ProjectFileReading reading = Read(projects);

        Assert.Multiple(() =>
        {
            Assert.That(reading is { IsReadable: false, Condition: ProjectCondition.NotMoved });
            Assert.That(reading.Reason, Does.StartWith("line 1"));
            Assert.That(OnDisk, Is.EqualTo("no title\n"));
        });

        File.WriteAllText(FilePath, Text());

        Assert.That(Read(projects).IsReadable, Is.True);
    }

    [Test]
    public void AFileAtTheOldKit_StaysPinned()
    {
        File.WriteAllText(FilePath, TestProjectsFolder.ProjectText("Old", kit: "method-v0.1"));

        Assert.That(Read(Projects()).Status, Is.EqualTo(ProjectReadingStatus.Pinned));
    }

    [Test]
    public void APlanThatDoesNotRead_IsUnreadable_AndNeitherFileIsWritten()
    {
        Read(Projects());
        string plan = Directory.GetFiles(Copies, "*.json").Single();
        File.WriteAllText(plan, "{");
        string file = OnDisk;

        ProjectFileReading reading = Read(Projects());

        Assert.Multiple(() =>
        {
            Assert.That(reading is { IsReadable: false, Condition: ProjectCondition.Unreadable });
            Assert.That(OnDisk, Is.EqualTo(file));
            Assert.That(File.ReadAllText(plan), Is.EqualTo("{"));
        });
    }

    [Test]
    public void APlanThatDoesNotRead_GoesBackToItsBackup()
    {
        StoredProjects projects = Projects();
        projects.Change(Read(projects), project => project.SetTitle("Shop", "One"));
        projects.Change(Read(projects), project => project.SetTitle("One", "Two"));
        File.WriteAllText(Directory.GetFiles(Copies, "*.json").Single(), "{");
        StoredProjects restarted = Projects();

        restarted.RestoreBackup(Read(restarted));

        Assert.That(Read(restarted).File!.Title, Is.EqualTo("One"));
    }

    [Test]
    public void APlanThatDoesNotRead_IsBroughtInAgainFromItsFile()
    {
        StoredProjects projects = Projects();
        projects.Change(Read(projects), project => project.SetTitle("Shop", "One"));
        File.WriteAllText(Directory.GetFiles(Copies, "*.json").Single(), "{");
        StoredProjects restarted = Projects();

        restarted.ImportAgain(Read(restarted));

        Assert.That(Read(restarted).File!.Title, Is.EqualTo("One"));
        Assert.That(Directory.GetFiles(Copies, "*.json.*"), Is.Not.Empty, "the plan that does not read is kept aside");
    }

    [Test]
    public void APlanBroughtInAgain_KeepsTheLastGoodBackup_AndTheDamagedPlan()
    {
        StoredProjects projects = Projects();
        projects.Change(Read(projects), project => project.SetTitle("Shop", "One"));
        projects.Change(Read(projects), project => project.SetTitle("One", "Two"));
        File.WriteAllText(Directory.GetFiles(Copies, "*.json").Single(), "{");
        StoredProjects restarted = Projects();

        restarted.ImportAgain(Read(restarted));

        Assert.Multiple(() =>
        {
            Assert.That(Read(restarted).File!.Title, Is.EqualTo("Two"));
            Assert.That(File.ReadAllText(Directory.GetFiles(Copies, "*.json.bak").Single()), Does.Contain("One").And.Not.Contain("Two"));
            Assert.That(Directory.GetFiles(Copies, "*.json.*").Select(File.ReadAllText), Does.Contain("{"));
        });
    }

    [Test]
    public void APlanThatDoesNotRead_IsKeptAsideOnce_HoweverOftenItIsRead()
    {
        Read(Projects());
        File.WriteAllText(Directory.GetFiles(Copies, "*.json").Single(), "{");
        StoredProjects projects = Projects();

        Read(projects);
        Read(projects);
        Read(projects);

        Assert.That(Directory.GetFiles(Copies, "*.json.unreadable*"), Has.Length.EqualTo(1));
    }

    [Test]
    public void APlanMended_ReadsAgainWithoutARestart()
    {
        StoredProjects projects = Projects();
        Read(projects);
        string plan = Directory.GetFiles(Copies, "*.json").Single();
        string good = File.ReadAllText(plan);
        File.WriteAllText(plan, "{");
        Read(projects);

        File.WriteAllText(plan, good);

        Assert.That(Read(projects).IsReadable, Is.True);
    }

    [Test]
    public void APlanThatReads_IsNeitherRestoredNorBroughtInAgain()
    {
        StoredProjects projects = Projects();
        projects.Change(Read(projects), project => project.SetTitle("Shop", "One"));
        projects.Change(Read(projects), project => project.SetTitle("One", "Two"));

        Assert.Throws<ProjectEditRefusedException>(() => projects.RestoreBackup(Read(projects)));
        Assert.Throws<ProjectEditRefusedException>(() => projects.ImportAgain(Read(projects)));
        Assert.That(Read(Projects()).File!.Title, Is.EqualTo("Two"));
    }

    [Test]
    public void AFileThatCouldNotBeBroughtIn_IsTriedAgainOnlyOnceItChanges()
    {
        File.WriteAllText(FilePath, "no title\n");
        CountedImport import = new(new ProjectFileImport(Copies, () => _now));
        IProjectRepository repository = Repository();
        StoredProjects projects = new(repository, new ProjectIntake(repository, import), new ProjectFileExport(Copies, () => _now), () => _now);

        Read(projects);
        Read(projects);
        Read(projects);
        int unchanged = import.Imports;
        File.WriteAllText(FilePath, Text());

        Assert.That((unchanged, Read(projects).IsReadable, import.Imports), Is.EqualTo((1, true, 2)));
    }

    [Test]
    public void AnImportThatThrows_IsTriedAgainOnlyOnceTheFileChanges()
    {
        CountedImport import = new(new FailsFor(Shop, new ProjectFileImport(Copies, () => _now)));
        IProjectRepository repository = Repository();
        StoredProjects projects = new(repository, new ProjectIntake(repository, import), new ProjectFileExport(Copies, () => _now), () => _now);

        Read(projects);
        Read(projects);
        int unchanged = import.Imports;
        File.WriteAllText(FilePath, Text(" (Next)"));
        Read(projects);

        Assert.That((unchanged, import.Imports), Is.EqualTo((1, 2)));
    }

    [Test]
    public void AReadingTakenBeforeACardCameToWork_IsStillCurrent()
    {
        StoredProjects projects = Projects();
        ProjectFileReading reading = Read(projects);

        projects.ActiveCards = new HashSet<string> { "seller" };

        Assert.That(projects.IsCurrent(reading), Is.True);
    }

    [Test]
    public void AChange_NeverWaitsForAnotherProjectBeingBroughtIn()
    {
        _projects.Write("another/project.md", Text());
        using ManualResetEventSlim importing = new();
        using ManualResetEventSlim release = new();
        IProjectRepository repository = Repository();
        StoredProjects projects = new(repository, new ProjectIntake(repository, new HeldFor("another", importing, release,
            new ProjectFileImport(Copies, () => _now))), new ProjectFileExport(Copies, () => _now), () => _now);
        ProjectFileReading shop = projects.Read(_projects.Folder, Shop)!;
        Task reading = Task.Run(() => projects.Read(_projects.Folder, "another"));
        importing.Wait(TimeSpan.FromSeconds(10));

        Task change = Task.Run(() => projects.Change(shop, project => project.SetTitle("Shop", "One")));
        bool changedMeanwhile = change.Wait(TimeSpan.FromSeconds(5));
        release.Set();
        reading.Wait(TimeSpan.FromSeconds(10));

        Assert.That(changedMeanwhile, Is.True, "a change to one project went ahead while another was being brought in");
    }

    [Test]
    public void AListThatDoesNotRead_BringsNothingInAgain()
    {
        Read(Projects());
        File.WriteAllText(Path.Combine(_data, "projects.json"), "{");

        ProjectFileReading reading = Read(Projects());

        Assert.That(reading.IsReadable, Is.False);
        Assert.That(reading.Reason, Does.Contain("the list of projects"));
        Assert.That(Directory.GetFiles(Copies, "*.json"), Has.Length.EqualTo(1));
    }

    [Test]
    public void AHomeFolderRenamed_IsTheSameProject()
    {
        StoredProjects projects = Projects();
        projects.Change(Read(projects), project => project.TickCriterion("0.1", 0, "It sells", true, "PR 1").OrRefuse());
        Directory.Move(_projects.Home(Shop), _projects.Home("store"));

        ProjectFileReading reading = Projects().ReadAll(_projects.Folder).Single();

        Assert.That((reading.Name, reading.File!.Name), Is.EqualTo(("store", "store")));
        Assert.That(Repository().List(), Has.Count.EqualTo(1));
        Assert.That(History().Select(entry => entry.Kind), Does.Contain(ProjectChangeKind.CriterionMet));
    }

    [Test]
    public void AHomeFolderCopied_IsAnotherProject()
    {
        Read(Projects());
        _projects.Write("copy/project.md", OnDisk);

        Projects().ReadAll(_projects.Folder);

        Assert.That(Repository().List().Select(project => project.Id).Distinct().Count(), Is.EqualTo(2));
    }

    [Test]
    public void ACardAtWork_PutsItsObjectiveUnderWay()
    {
        StoredProjects projects = Projects();
        projects.ActiveCards = new HashSet<string> { "seller" };

        Assert.That(Read(projects).File!.Objectives[0].State, Is.EqualTo(PlanState.UnderWay));
    }

    [Test]
    public void AProjectsFolderThatDoesNotExist_IsUnreadable()
    {
        ProjectFileReading reading = Projects().ReadAll(Path.Combine(_projects.Folder, "not-here")).Single();

        Assert.That((reading.Name, reading.Reason), Is.EqualTo(("not-here", "the projects folder does not exist")));
    }

    [TestCase(null)]
    [TestCase("  ")]
    public void NoFolderSet_ReadsNothing(string? folder) => Assert.That(Projects().ReadAll(folder), Is.Empty);

    [Test]
    public void FoldersWithoutAProjectFile_AreLeftOut()
    {
        _projects.Write("a-proposal/proposal.md", "# Not a project\n");

        Assert.That(Projects().ReadAll(_projects.Folder), Has.Count.EqualTo(1));
        Assert.That(Projects().Read(_projects.Folder, "a-proposal"), Is.Null);
    }

    [Test]
    public void TheMigration_BringsEveryProjectIn_AndWritesNothingInItsHome()
    {
        _projects.Write("broken/project.md", "no title\n");
        string before = OnDisk;

        new ProjectsIntoStore(Intake(Repository())).Move(_projects.Folder);

        IReadOnlyList<ListedProject> listed = Repository().List();
        Assert.Multiple(() =>
        {
            Assert.That(listed.Count(project => project.NotMoved is null), Is.EqualTo(1));
            Assert.That(listed.Single(project => project.NotMoved is not null).Home, Is.EqualTo(_projects.Home("broken")));
            Assert.That(OnDisk, Is.EqualTo(before));
        });
    }

    [Test]
    public void TheMigration_RunAgain_ChangesNothing()
    {
        new ProjectsIntoStore(Intake(Repository())).Move(_projects.Folder);
        Dictionary<string, string> before = Data();

        new ProjectsIntoStore(Intake(Repository())).Move(_projects.Folder);

        Assert.That(Data(), Is.EqualTo(before));
    }

    // Each number stops the move at the next thing it writes, before or after writing it; the last lets it finish.
    [Test]
    public void TheMigration_StoppedAnywhere_IsFinishedByTheNext([Range(0, 12)] int step)
    {
        _projects.Write("another/project.md", Text());
        Dictionary<string, string> homes = Homes();
        IProjectRepository stopping = new StopsAt(Repository(), step);

        try
        {
            new ProjectsIntoStore(Intake(stopping)).Move(_projects.Folder);
        }
        catch (InvalidOperationException)
        {
        }

        Dictionary<string, string> originals = Data().Where(file => file.Key.Contains(".imported", StringComparison.Ordinal)).ToDictionary();
        new ProjectsIntoStore(Intake(Repository())).Move(_projects.Folder);

        Assert.Multiple(() =>
        {
            Assert.That(Homes(), Is.EqualTo(homes), "no home is touched");
            Assert.That(Repository().List().Select(project => Path.GetFileName(project.Home)), Is.EquivalentTo(new[] { "another", Shop }));
            Assert.That(Repository().List(), Has.All.Matches<ListedProject>(project => project.NotMoved is null));
            Assert.That(Data().Keys.Count(file => file.EndsWith(".json", StringComparison.Ordinal)), Is.EqualTo(3), "the list and two plans, none doubled");
            Assert.That(Data().Keys.Count(file => file.EndsWith(".imported.md", StringComparison.Ordinal)), Is.EqualTo(2));
            Assert.That(originals, Is.SubsetOf(Data()));
            Assert.That(Projects().ReadAll(_projects.Folder), Has.All.Matches<ProjectFileReading>(reading => reading.IsReadable));
            Assert.That(Directory.GetFiles(Copies, "*.outside-*"), Is.Empty);
        });
    }

    [Test]
    public void AFileChangedBetweenTwoTriesAtMovingIt_IsMovedAsItNowIs_AndBothAreKept()
    {
        Assert.That(new ProjectsIntoStore(Intake(new StopsAt(Repository(), 3))).Move(_projects.Folder), Has.One.Contains("was not moved"));
        string first = OnDisk;
        File.WriteAllText(FilePath, first.Replace("It sells", "It sells well", StringComparison.Ordinal));
        string second = OnDisk;

        Assert.That(Read(Projects()).File!.Objectives[0].Criteria[0].Text, Is.EqualTo("It sells well"));
        Assert.That(Data().Where(file => file.Key.Contains(".imported", StringComparison.Ordinal)).Select(file => file.Value), Is.EquivalentTo(new[] { first, second }));
        Assert.That(Directory.GetFiles(Copies, "*.outside-*"), Is.Empty);
    }

    [Test]
    public void AFileThatIsNotUtf8_IsNotMoved_AndIsLeftAlone()
    {
        byte[] bytes = [.. System.Text.Encoding.ASCII.GetBytes(Text()), 0xA3, (byte)'\n'];
        File.WriteAllBytes(FilePath, bytes);

        ProjectFileReading reading = Read(Projects());

        Assert.That((reading.Condition, reading.Reason), Is.EqualTo((ProjectCondition.NotMoved, "not brought into Theseus: project.md is not plain UTF-8 text")));
        Assert.That(File.ReadAllBytes(FilePath), Is.EqualTo(bytes));
    }

    [Test]
    public void TheMigration_WhoseListCannotBeRead_LeavesEverythingAlone()
    {
        File.WriteAllText(Path.Combine(_data, "projects.json"), "{");
        Dictionary<string, string> before = Data();

        new ProjectsIntoStore(Intake(Repository())).Move(_projects.Folder);

        Assert.That(before, Is.SubsetOf(Data()));
        Assert.That(Directory.Exists(Copies), Is.False);
    }

    [Test]
    public void TheMigration_PastAFileItCannotOpen_MovesTheRest_AndStartsTheBoard()
    {
        _projects.Write("another/project.md", Text());
        string held = Path.Combine(_projects.Home("another"), ProjectFile.FileName);
        IReadOnlyList<string> said;

        using (new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            said = new ProjectsIntoStore(Intake(Repository())).Move(_projects.Folder);
        }

        Assert.That(said.Count(line => line.Contains("another was not moved", StringComparison.Ordinal)), Is.EqualTo(1));
        Assert.That(said, Has.One.EndsWith($"{Shop} was moved"));
        Assert.That(Projects().ReadAll(_projects.Folder), Has.All.Matches<ProjectFileReading>(reading => reading.IsReadable));
    }

    [Test]
    public void TheMigration_PastAnImportThatFailsUnexpectedly_MovesTheRest_AndListsItNotMoved()
    {
        _projects.Write("another/project.md", Text());
        IProjectRepository repository = Repository();
        ProjectIntake intake = new(repository, new FailsFor("another", new ProjectFileImport(Copies, () => _now)));

        IReadOnlyList<string> said = new ProjectsIntoStore(intake).Move(_projects.Folder);

        Assert.That(said, Has.One.EndsWith($"{Shop} was moved"));
        Assert.That(repository.List().Single(listed => listed.Home.EndsWith("another", StringComparison.Ordinal)).NotMoved,
            Does.Contain("not as expected"));
    }

    [TestCase(null)]
    [TestCase("not-here")]
    public void TheMigration_WithNoProjectsFolder_DoesNothing(string? folder)
    {
        new ProjectsIntoStore(Intake(Repository())).Move(folder);

        Assert.That(Data(), Is.Empty);
    }

    [Test]
    public void EachListedSlug_HasItsRecordsAttached()
    {
        _projects.Write("a-project/project.md",
            TestProjectsFolder.ProjectText("A project", body: TestProjectsFolder.OneObjective("started", "not-started")));
        _projects.Write("a-project/work/started/research.md", "# Research\n");

        IReadOnlyDictionary<string, WorkstreamArtefacts> artefacts = Projects().ReadAll(_projects.Folder).Single(reading => reading.Name == "a-project").Artefacts;

        Assert.That(artefacts["started"].Files, Is.EquivalentTo(new[] { "research.md" }));
        Assert.That(artefacts["not-started"].Source.Exists, Is.False);
    }

    [Test]
    public void Reading_StartsNoProcess()
    {
        string source = Path.Combine(new SourceTree().Infrastructure, "Persistence", "Projects");

        Assert.That(Directory.Exists(source), Is.True, $"the source folder is not at {source}: this test would guard nothing");

        IEnumerable<string?> starting = Directory.EnumerateFiles(source, "*.cs")
            .Where(file => File.ReadAllText(file).Contains("Process", StringComparison.Ordinal))
            .Select(Path.GetFileName);

        Assert.That(starting, Is.Empty, "records are read as plain files, never with git or another process");
    }

    private IReadOnlyList<HistoryEntry> History()
    {
        IProjectRepository repository = Repository();

        return repository.Load(repository.List().Single().Id)!.State.History;
    }

    private Dictionary<string, string> Data() => Directory.GetFiles(_data, "*", SearchOption.AllDirectories)
        .ToDictionary(file => Path.GetRelativePath(_data, file), File.ReadAllText);

    private Dictionary<string, string> Homes() => Directory.GetFiles(_projects.Folder, "*", SearchOption.AllDirectories)
        .ToDictionary(file => file, File.ReadAllText);

    // A store that stops dead at its nth step: each write is two, before it is made and after.
    private sealed class StopsAt(IProjectRepository real, int step) : IProjectRepository
    {
        private int _steps;

        public string? Problem => real.Problem;

        public IReadOnlyList<ListedProject> List() => real.List();

        public bool Put(ListedProject project) => Around(() => real.Put(project));

        public Project? Load(ProjectId id) => real.Load(id);

        public bool Save(Project project) => Around(() => real.Save(project));

        public void Reopen(ProjectId id) => real.Reopen(id);

        public bool SetAside(ProjectId id) => real.SetAside(id);

        public bool HasBackup(ProjectId id) => real.HasBackup(id);

        public bool RestoreBackup(ProjectId id) => real.RestoreBackup(id);

        private bool Around(Func<bool> write)
        {
            Step();
            bool written = write();
            Step();

            return written;
        }

        private void Step()
        {
            if (_steps++ == step)
            {
                throw new InvalidOperationException("stopped");
            }
        }
    }

    private sealed class HeldFor(string folder, ManualResetEventSlim importing, ManualResetEventSlim release, IProjectImport real)
        : IProjectImport
    {
        public ImportedProject Import(string home, ProjectId id)
        {
            if (home.EndsWith(folder, StringComparison.Ordinal))
            {
                importing.Set();
                release.Wait(TimeSpan.FromSeconds(30));
            }

            return real.Import(home, id);
        }
    }

    private sealed class FailsFor(string folder, IProjectImport real) : IProjectImport
    {
        public ImportedProject Import(string home, ProjectId id) => home.EndsWith(folder, StringComparison.Ordinal)
            ? throw new InvalidOperationException("not as expected")
            : real.Import(home, id);
    }

    private sealed class CountedImport(IProjectImport real) : IProjectImport
    {
        public int Imports { get; private set; }

        public ImportedProject Import(string home, ProjectId id)
        {
            Imports++;

            return real.Import(home, id);
        }
    }
}
