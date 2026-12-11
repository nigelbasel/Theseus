using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Tests.Projects;

/// <summary>
/// Project-file writes run on the caller's thread, one at a time, so a tool's write never waits on the window's thread;
/// until the board's reading shows a write, the next write and every reader see the file as written.
/// </summary>
[TestFixture]
public class ProjectFileWritesTests
{
    private static readonly ProjectFileReading AsRead = Reading("A");

    [Test]
    public void ASecondWrite_BeforeTheBoardShowsTheFirst_IsMadeOnTheFileAsWritten()
    {
        MemoryProjectFile file = new MemoryProjectFile("A");
        ProjectFileWrites writes = new ProjectFileWrites(file);

        writes.Write(AsRead, Adds("b"));
        ProjectFileReading second = writes.Write(AsRead, Adds("c"));

        Assert.That(second.Text, Is.EqualTo("Abc"));
        Assert.That(file.Text, Is.EqualTo("Abc"));
    }

    [Test]
    public void AWriteMadeOnTheLatestReading_KeepsTheBoardsReadingBehindIt_ForTheWriteAfter()
    {
        MemoryProjectFile file = new MemoryProjectFile("A");
        ProjectFileWrites writes = new ProjectFileWrites(file);

        writes.Write(AsRead, Adds("b"));
        writes.Write(writes.Latest(AsRead)!, Adds("c"));
        writes.Write(writes.Latest(AsRead)!, Adds("d"));

        Assert.That(writes.Latest(AsRead)!.Text, Is.EqualTo("Abcd"));
        Assert.That(file.Text, Is.EqualTo("Abcd"));
    }

    [Test]
    public void TheLatestReading_IsTheOneWritten_UntilTheBoardShowsIt()
    {
        ProjectFileWrites writes = new ProjectFileWrites(new MemoryProjectFile("A"));
        ProjectFileReading written = writes.Write(AsRead, Adds("b"));
        ProjectFileReading shown = Reading("Ab");

        Assert.That(writes.Latest(AsRead), Is.SameAs(written));
        Assert.That(writes.Latest(shown), Is.SameAs(shown));
    }

    [Test]
    public void ABoardReadingThatMovedOnWithoutTheWrite_IsTakenAsItIs_AndTheWriteIsForgotten()
    {
        ProjectFileWrites writes = new ProjectFileWrites(new MemoryProjectFile("A"));
        writes.Write(AsRead, Adds("b"));
        ProjectFileReading edited = Reading("edited by hand");

        Assert.That(writes.Latest(edited), Is.SameAs(edited));
        Assert.That(writes.Latest(AsRead), Is.SameAs(AsRead));
    }

    [Test]
    public void Writes_FromTwoThreads_RunOneAtATime()
    {
        MemoryProjectFile file = new MemoryProjectFile("A") { Writing = new ManualResetEventSlim(false) };
        ProjectFileWrites writes = new ProjectFileWrites(file);

        Task first = Task.Run(() => writes.Write(AsRead, Adds("b")));
        Assert.That(SpinWait.SpinUntil(() => file.Applying == 1, TimeSpan.FromSeconds(10)), Is.True);
        Task second = Task.Run(() => writes.Write(AsRead, Adds("c")));

        Assert.That(second.Wait(TimeSpan.FromMilliseconds(200)), Is.False);
        file.Writing.Set();

        Assert.That(Task.WaitAll([first, second], TimeSpan.FromSeconds(10)), Is.True);
        Assert.That(file.MostAtOnce, Is.EqualTo(1));
        Assert.That(file.Text, Is.EqualTo("Abc"));
    }

    [Test]
    public void TheLatestReading_IsGivenAtOnce_WhileAWriteWaitsOnTheDisk()
    {
        MemoryProjectFile file = new MemoryProjectFile("A");
        ProjectFileWrites writes = new ProjectFileWrites(file);
        ProjectFileReading written = writes.Write(AsRead, Adds("b"));
        file.Writing = new ManualResetEventSlim(false);

        Task stalled = Task.Run(() => writes.Write(AsRead, Adds("c")));
        Assert.That(SpinWait.SpinUntil(() => file.Applying == 1, TimeSpan.FromSeconds(10)), Is.True);

        Task<ProjectFileReading?> latest = Task.Run(() => writes.Latest(AsRead));
        bool given = latest.Wait(TimeSpan.FromMilliseconds(500));
        file.Writing.Set();

        Assert.That(given, Is.True);
        Assert.That(latest.Result, Is.SameAs(written));
        Assert.That(stalled.Wait(TimeSpan.FromSeconds(10)), Is.True);
    }

    private static Action<Project> Adds(string text) => project => project.SetTitle(project.State.Title, project.State.Title + text);

    private static ProjectFileReading Reading(string text) =>
        ProjectFileReading.Unreadable("a-project", "a stand-in reading") with { Folder = "home", Text = text };

    /// <summary>One project's file in memory, refusing an edit made on any text but its own, as the real file does.</summary>
    private sealed class MemoryProjectFile(string text) : IProjectReadings
    {
        private int _applying;
        private int _mostAtOnce;

        public string Text { get; private set; } = text;

        public ManualResetEventSlim? Writing { get; set; }

        public int Applying => Volatile.Read(ref _applying);

        public int MostAtOnce => Volatile.Read(ref _mostAtOnce);

        public IReadOnlyList<ProjectFileReading> ReadAll(string? projectsFolder) => [];

        public ProjectFileReading? Read(string projectsFolder, string name) => null;

        public bool IsCurrent(ProjectFileReading reading) => reading.Text == Text;

        public IReadOnlySet<string> ActiveCards { get; set; } = new HashSet<string>();

        public void RestoreBackup(ProjectFileReading reading) => throw new NotSupportedException();

        public void ImportAgain(ProjectFileReading reading) => throw new NotSupportedException();

        public ProjectFileReading Change(ProjectFileReading reading, Action<Project> change)
        {
            int now = Interlocked.Increment(ref _applying);
            _mostAtOnce = Math.Max(_mostAtOnce, now);

            try
            {
                Writing?.Wait(TimeSpan.FromSeconds(10));

                if (reading.Text != Text)
                {
                    throw new ProjectEditRefusedException("changed since it was read");
                }

                Project project = new(new ProjectState(new ProjectId("p"), "p", Text));
                change(project);
                Text = project.State.Title;

                return Reading(Text);
            }
            finally
            {
                Interlocked.Decrement(ref _applying);
            }
        }
    }
}
