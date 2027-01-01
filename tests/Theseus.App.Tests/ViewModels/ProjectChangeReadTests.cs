using System.Diagnostics;
using Theseus.Model.Projects;
using Theseus.Tests.Performance;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>A project file changed on disk is shown without the window's thread reading anything.</summary>
[TestFixture]
public class ProjectChangeReadTests
{
    private const string Project = "ledger-export";

    [Test]
    public void AProjectFileChangedOnDisk_IsReadAndLaidOut_WithNoReadOnTheWindowsThread()
    {
        using ShellFixture fixture = new(new DateTimeOffset(2026, 12, 17, 13, 36, 0, TimeSpan.Zero));
        using TestProjectsFolder projects = TestProjectsFolder.Create();
        string file = $"{Project}/{ProjectFile.FileName}";
        projects.Write(file, TestProjectsFolder.ProjectText("Ledger export"));
        fixture.Settings.Settings = fixture.Settings.Settings with { ProjectsFolder = projects.Folder };
        StandInWindow window = new(fixture.Dispatcher);
        window.Run(fixture.Shell.Refresh);
        Assert.That(IsShown("Ledger export"), Is.True, "the project was never shown");
        fixture.Shell.ReadOffThread = (_, work) => Task.Run(work);
        fixture.RanAndCrashed("a-card-long-gone", fixture.Clock.UtcNow.AddDays(-9));
        fixture.Reads.Takes = TimeSpan.FromTicks(1);

        projects.Write(file, TestProjectsFolder.ProjectText("Ledger archive"));

        Assert.That(IsShown("Ledger archive"), Is.True, "the change was never shown");
        Assert.That(fixture.Reads.OnTheWindow, Is.Empty);

        bool IsShown(string title)
        {
            Stopwatch waited = Stopwatch.StartNew();

            while (waited.Elapsed < TimeSpan.FromSeconds(20) && fixture.Shell.Board.ProjectCards.All(card => card.Title != title))
            {
                window.Settle(TimeSpan.FromMilliseconds(100));
            }

            return fixture.Shell.Board.ProjectCards.Any(card => card.Title == title);
        }
    }
}
