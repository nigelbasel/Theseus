using Theseus.Model.Links;
using Theseus.Model.Persistence;
using Theseus.Model.Projects;
using Theseus.Tests.Persistence;
using static Theseus.Tests.Projects.ProjectViewFixtures;

namespace Theseus.Tests.Projects;

/// <summary>The window asks and notes on its own thread, so neither may wait while the file is read in the background.</summary>
[TestFixture]
public class DoneBeforeLessonsWhileReadingTests
{
    private static readonly TimeSpan GivesUpAfter = TimeSpan.FromSeconds(5);

    private TestProjectsFolder _folder = null!;
    private ManualResetEventSlim _letGo = null!;
    private SaveOnItsOwnThread _holding = null!;
    private DoneBeforeLessons _done = null!;
    private SaveOnItsOwnThread _reading = null!;

    private string File => Path.Combine(_folder.Folder, "done-before-lessons.json");

    [SetUp]
    public void SetUp()
    {
        _folder = TestProjectsFolder.Create();
        System.IO.File.WriteAllText(File, $$"""{ "{{OneProject}}": [] }""");
        _letGo = new ManualResetEventSlim();
        _done = new DoneBeforeLessons(File);
        _holding = SaveOnItsOwnThread.Start(() => SaveMoves.Shared.Read(File, () =>
        {
            _letGo.Wait();

            return true;
        }));
        _holding.WaitUntilBlocked();
        _reading = SaveOnItsOwnThread.Start(_done.Read);
        _reading.WaitUntilBlocked();
    }

    [TearDown]
    public void TearDown()
    {
        _letGo.Set();
        _holding.Join();
        _reading.Join();
        _letGo.Dispose();
        _folder.Dispose();
    }

    [Test]
    public void AskingForAPiecesLessons_DoesNotWaitForTheFile()
    {
        Task<bool> asking = Task.Run(() => _done.AsksFor(OneProject, APiece));

        Assert.That(asking.Wait(GivesUpAfter), Is.True, "it waited for the file");
        Assert.That(asking.Result, Is.False);
    }

    [Test]
    public void NotingTheWorkDone_DoesNotWaitForTheFile()
    {
        ProjectFileReading reading = WriteOne(_folder, "feature", Files("plan.md"), objectiveDone: true);
        ProjectSet projects = new([reading], ProjectMembers.From([reading]),
            new ProjectBoardFacts([], [], [Card(ACard)], Array.Empty<Link>(), StageReports.None));

        Assert.That(Task.Run(() => _done.Note(projects.All)).Wait(GivesUpAfter), Is.True, "it waited for the file");
    }

    [Test]
    public void OnceTheFileIsRead_ItsProjectsAreAskedForLessons()
    {
        _letGo.Set();
        _reading.Join();

        Assert.That(_done.AsksFor(OneProject, APiece), Is.True);
    }
}
