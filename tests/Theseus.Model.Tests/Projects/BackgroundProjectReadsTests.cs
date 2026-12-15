using System.Diagnostics;
using Theseus.Model.Projects;

namespace Theseus.Tests.Projects;

/// <summary>
/// Projects are read off the board's thread: a refresh never waits for a read, one read runs at a time, the same folder
/// is read again only once it is marked stale (the watcher, 1.1b AC 3), never on a timer, and a failure leaves the
/// projects unreadable rather than escaping.
/// </summary>
[TestFixture]
public class BackgroundProjectReadsTests
{
    private static readonly ProjectFileReading Read = ProjectFileReading.Unreadable("a-project", "a stand-in reading");

    private ManualResetEventSlim _readAnswers = null!;
    private SemaphoreSlim _posted = null!;
    private List<string> _reads = null!;

    [SetUp]
    public void SetUp()
    {
        _readAnswers = new ManualResetEventSlim(false);
        _posted = new SemaphoreSlim(0);
        _reads = [];
    }

    [TearDown]
    public void TearDown()
    {
        _readAnswers.Set();
        _readAnswers.Dispose();
        _posted.Dispose();
    }

    private BackgroundProjectReads Reads(Func<string, IReadOnlyList<ProjectFileReading>>? read = null) =>
        new(new FakeProjectRepository(read ?? (folder =>
            {
                lock (_reads)
                {
                    _reads.Add(folder);
                }

                _readAnswers.Wait(TimeSpan.FromSeconds(10));

                return [Read];
            })),
            action =>
            {
                action();
                _posted.Release();
            });

    private void WaitForTheResult() => Assert.That(_posted.Wait(TimeSpan.FromSeconds(10)), Is.True, "the read never came back");

    [Test]
    public void ACardComingToWork_HasItsProjectReadAgain_AndNoOther()
    {
        _readAnswers.Set();
        ProjectFileReading[] projects = [Project("shop", "seller"), Project("farm", "grower")];
        FakeProjectRepository repository = new(_ => projects);
        BackgroundProjectReads reads = new(repository, action => { action(); _posted.Release(); });
        reads.Request("folder");
        WaitForTheResult();

        reads.CardsAtWork(["seller", "a card in no project"]);
        reads.Request("folder");
        WaitForTheResult();
        reads.CardsAtWork(["seller", "a card in no project"]);
        reads.Request("folder");

        Assert.That(repository.SingleReads, Is.EqualTo(1));
        Assert.That(repository.ActiveCards, Does.Contain("seller"));
        Assert.That(repository.WholeReads, Is.EqualTo(1));
    }

    private static ProjectFileReading Project(string name, string card) => ProjectFileReader.Read(name, TestProjectsFolder.ProjectText(name,
        body: $"## Phase 0: Start\n\n### Objective 0.1: Go\n- [ ] Gone.\n\n**Pipeline:** feature\n| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n| {card} | {card} | none | r |\n"));

    [Test]
    public void ARequest_ReturnsWithoutWaitingForTheRead()
    {
        BackgroundProjectReads reads = Reads();

        reads.Request(@"C:\projects");

        Assert.That(reads.IsReading, Is.True);
        Assert.That(reads.Current, Is.Empty, "the read has not answered yet");

        _readAnswers.Set();
        WaitForTheResult();

        Assert.That((reads.IsReading, reads.Current.Single()), Is.EqualTo((false, Read)));
    }

    [Test]
    public void OneReadRunsAtATime_AndAFolderChangedMeanwhileIsReadAfterIt()
    {
        BackgroundProjectReads reads = Reads();
        int changed = 0;
        reads.Changed += (_, _) => changed++;

        reads.Request(@"C:\projects");
        reads.Request(@"C:\other");
        reads.Request(@"C:\other");

        Assert.That(_reads, Has.Count.LessThanOrEqualTo(1));

        _readAnswers.Set();
        WaitForTheResult();
        WaitForTheResult();

        Assert.That(_reads, Is.EqualTo(new[] { @"C:\projects", @"C:\other" }));
        Assert.That(changed, Is.EqualTo(2));
    }

    [Test]
    public void AFolderChangedAndChangedBack_DuringARead_IsNotReadAgainAfterIt()
    {
        BackgroundProjectReads reads = Reads();

        reads.Request(@"C:\projects");
        reads.Request(@"C:\other");
        reads.Request(@"C:\projects");

        _readAnswers.Set();
        WaitForTheResult();

        Assert.That(_posted.Wait(TimeSpan.FromMilliseconds(500)), Is.False, "no second read follows");
        Assert.That(_reads, Is.EqualTo(new[] { @"C:\projects" }));
    }

    [Test]
    public void TheSameFolder_IsNotReadAgain_UntilItIsMarkedStale()
    {
        _readAnswers.Set();
        BackgroundProjectReads reads = Reads();

        reads.Request(@"C:\projects");
        WaitForTheResult();
        reads.Request(@"C:\projects");
        reads.Request(@"C:\projects");

        Assert.That(_reads, Has.Count.EqualTo(1), "no timer: an unchanged folder is not read again");

        reads.MarkStale();
        reads.Request(@"C:\projects");
        WaitForTheResult();

        Assert.That(_reads, Has.Count.EqualTo(2));
    }

    [Test]
    public void MarkedStaleDuringARead_IsReadOnceMoreAfterIt()
    {
        BackgroundProjectReads reads = Reads();

        reads.Request(@"C:\projects");
        reads.MarkStale();
        reads.Request(@"C:\projects");

        _readAnswers.Set();
        WaitForTheResult();
        WaitForTheResult();

        Assert.That(_reads, Has.Count.EqualTo(2), "a file changed under the read is read again");
    }

    [Test]
    public void AProjectJustWritten_ReplacesItsReadingAtOnce_AndItsMembersWithIt()
    {
        ProjectFileReading before = ProjectFileReader.Read("p", TestProjectsFolder.ProjectText("P", body: TestProjectsFolder.OneObjective("a-slug"))
            .Replace("| A workstream |", "| old-card |", StringComparison.Ordinal));
        ProjectFileReading after = ProjectFileReader.Read("p", TestProjectsFolder.ProjectText("P", body: TestProjectsFolder.OneObjective("a-slug"))
            .Replace("| A workstream |", "| new-card |", StringComparison.Ordinal));
        BackgroundProjectReads reads = Reads(_ =>
        {
            _readAnswers.Wait(TimeSpan.FromSeconds(10));

            return [before];
        });
        _readAnswers.Set();
        reads.Request(@"C:\projects");
        WaitForTheResult();
        int changed = 0;
        reads.Changed += (_, _) => changed++;

        reads.Replace(after);

        Assert.That((reads.Current.Single(), changed), Is.EqualTo((after, 1)));
        Assert.That((reads.Members.Of("old-card"), reads.Members.Of("new-card")?.Slug), Is.EqualTo(((ProjectMember?)null, "a-slug")));
    }

    [Test]
    public void OneProjectMarkedStale_IsReadAlone_AndTheOthersKeepTheirReadings()
    {
        ProjectFileReading a = ProjectFileReading.Unreadable("a", "first");
        ProjectFileReading b = ProjectFileReading.Unreadable("b", "first");
        ProjectFileReading bAgain = ProjectFileReading.Unreadable("b", "second");
        IReadOnlyList<ProjectFileReading> onDisk = [a, b];
        FakeProjectRepository projects = new FakeProjectRepository(_ => onDisk);
        BackgroundProjectReads reads = ReadsThrough(projects);
        reads.Request(@"C:\projects");
        WaitForTheResult();
        onDisk = [ProjectFileReading.Unreadable("a", "changed but not marked"), bAgain];

        reads.MarkStale(new ProjectFolderChange(new HashSet<string>(["b"], StringComparer.OrdinalIgnoreCase)));
        reads.Request(@"C:\projects");
        WaitForTheResult();

        Assert.Multiple(() =>
        {
            Assert.That(reads.Current, Is.EqualTo(new[] { a, bAgain }));
            Assert.That((projects.WholeReads, projects.SingleReads), Is.EqualTo((1, 1)), "one write to one project reads one project");
        });
    }

    [Test]
    public void AProjectWhoseFileHasGone_DropsOut_WhenItAloneIsReadAgain()
    {
        IReadOnlyList<ProjectFileReading> onDisk = [ProjectFileReading.Unreadable("a", "r"), ProjectFileReading.Unreadable("b", "r")];
        BackgroundProjectReads reads = ReadsThrough(new FakeProjectRepository(_ => onDisk));
        reads.Request(@"C:\projects");
        WaitForTheResult();
        onDisk = [onDisk[0]];

        reads.MarkStale("b");
        reads.Request(@"C:\projects");
        WaitForTheResult();

        Assert.That(reads.Current.Select(reading => reading.Name), Is.EqualTo(new[] { "a" }));
    }

    [Test]
    public void AChangeThatCannotBeToldApart_ReadsTheWholeFolder()
    {
        FakeProjectRepository projects = new FakeProjectRepository(_ => [Read]);
        BackgroundProjectReads reads = ReadsThrough(projects);
        reads.Request(@"C:\projects");
        WaitForTheResult();

        reads.MarkStale(ProjectFolderChange.Anywhere);
        reads.Request(@"C:\projects");
        WaitForTheResult();

        Assert.That((projects.WholeReads, projects.SingleReads), Is.EqualTo((2, 0)));
    }

    private BackgroundProjectReads ReadsThrough(IProjectReadings projects) =>
        new(projects, action =>
        {
            action();
            _posted.Release();
        });

    [Test]
    public void TheMembers_AreSavedWithTheRead_SoWhatIsPostedOnlyPutsItInPlace()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"theseus-reads-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);

        try
        {
            RememberedProjects remembered = new(Path.Combine(folder, "members.json"));
            List<bool> savedBeforePosting = [];
            BackgroundProjectReads reads = new(new FakeProjectRepository(_ => [Read]), action =>
            {
                savedBeforePosting.Add(File.Exists(remembered.FilePath));
                action();
                _posted.Release();
            }, remembered);

            reads.Request(@"C:\projects");
            WaitForTheResult();

            Assert.That(savedBeforePosting, Is.EqualTo(new[] { true }));
            Assert.That(reads.HasLanded, Is.True);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public void TheFolderCleared_IsShownAtOnce_WhileTheMembersWaitOnTheDisk()
    {
        InAFolder(folder =>
        {
            RememberedProjects remembered = new(Path.Combine(folder, "members.json"));
            BackgroundProjectReads reads = ReadsKept(_ => [OneCard("old-card", "a-slug")], remembered, null);
            reads.Request(@"C:\projects");
            WaitForTheResult();

            using (Held(remembered.FilePath))
            {
                Assert.That(Took(() => reads.Request(string.Empty)), Is.LessThan(500));
                Assert.That(reads.Current, Is.Empty);
            }

            Assert.That(() => new RememberedProjects(remembered.FilePath).Load().ByCard, Is.Empty.After(5000, 50));
        });
    }

    [Test]
    public void AProjectJustWritten_IsShownAtOnceWithItsIds_WhileTheyWaitOnTheDisk()
    {
        InAFolder(folder =>
        {
            string file = Path.Combine(folder, "piece-ids.json");
            BackgroundProjectReads reads = ReadsKept(_ => [OneCard("a-card", "a-slug")], null, new PieceIdBook(file));
            reads.Request(@"C:\projects");
            WaitForTheResult();

            using (Held(file))
            {
                Assert.That(Took(() => reads.Replace(OneCard("new-card", "new-slug"))), Is.LessThan(500));
                Assert.That(reads.Members.Of("new-card")?.PieceId, Is.Not.Null);
            }

            Assert.That(() => new PieceIdBook(file).IdFor("P", "new-slug"), Is.EqualTo(reads.Members.Of("new-card")!.PieceId).After(5000, 50));
        });
    }

    private BackgroundProjectReads ReadsKept(Func<string, IReadOnlyList<ProjectFileReading>> read, RememberedProjects? remembered, PieceIdBook? ids) =>
        new(new FakeProjectRepository(read), action =>
        {
            action();
            _posted.Release();
        }, remembered, ids);

    private static ProjectFileReading OneCard(string card, string slug) =>
        ProjectFileReader.Read("P", TestProjectsFolder.ProjectText("P", body: TestProjectsFolder.OneObjective(slug))
            .Replace("| A workstream |", $"| {card} |", StringComparison.Ordinal));

    private static double Took(Action action)
    {
        Stopwatch watch = Stopwatch.StartNew();
        action();

        return watch.Elapsed.TotalMilliseconds;
    }

    // Readable but not replaceable, as a file a scanner holds is.
    private static FileStream Held(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.Read);

    private static void InAFolder(Action<string> test)
    {
        string folder = Path.Combine(Path.GetTempPath(), $"theseus-reads-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);

        try
        {
            test(folder);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public void AReadBegunBeforeAChange_DoesNotPutTheOldPlanBack()
    {
        ProjectFileReading before = OneCard("old-card", "a-slug");
        ProjectFileReading after = OneCard("new-card", "a-slug");
        BackgroundProjectReads reads = Reads(_ =>
        {
            _readAnswers.Wait(TimeSpan.FromSeconds(10));

            return [before];
        });
        _readAnswers.Set();
        reads.Request("folder");
        WaitForTheResult();
        _readAnswers.Reset();
        reads.MarkStale();
        reads.Request("folder");

        reads.Replace(after);
        _readAnswers.Set();
        WaitForTheResult();

        Assert.That(reads.Current.Single(), Is.SameAs(after));
        Assert.That((reads.Members.Of("new-card")?.Project, reads.Members.Of("old-card")), Is.EqualTo(("P", (ProjectMember?)null)));

        reads.MarkStale();
        reads.Request("folder");
        WaitForTheResult();

        Assert.That(reads.Current.Single(), Is.SameAs(before), "a read begun after it is believed");
    }

    [Test]
    public void NoFolderSet_RunsNoRead()
    {
        BackgroundProjectReads reads = Reads();

        reads.Request("  ");

        Assert.That((_reads.Count, reads.IsReading, reads.Current.Count, reads.HasLanded), Is.EqualTo((0, false, 0, true)));
    }

    [Test]
    public void AReadThatThrows_LeavesTheFolderUnreadable_AndNothingEscapes()
    {
        BackgroundProjectReads reads = Reads(_ => throw new ArgumentOutOfRangeException("index"));

        reads.Request(@"C:\projects");
        WaitForTheResult();

        Assert.That(reads.Current.Single().Status, Is.EqualTo(ProjectReadingStatus.Unreadable));
        Assert.That(reads.Current.Single().Reason, Does.StartWith("could not be read:"));
    }
}
