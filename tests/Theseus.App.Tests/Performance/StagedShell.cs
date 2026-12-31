using System.Diagnostics;
using Theseus.App.ViewModels;
using Theseus.Model.Links;
using Theseus.Model.Persistence;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Performance;

/// <summary>
/// A shell over a copy of a data folder, its plans and its projects, with its links if it has any and no live session, refreshed
/// once and settled: a measurement may write to what it is given, so it is never given the fixture itself. The board is saved
/// as the app saves it, queued on the window's thread and written after.
/// </summary>
internal sealed class StagedShell : IDisposable
{
    private static readonly TimeSpan ReadLimit = TimeSpan.FromMinutes(2);

    private readonly string _stage;

    public StagedShell(DataFolderPaths paths)
    {
        _stage = Path.Combine(Path.GetTempPath(), "theseus-staged-" + Guid.NewGuid().ToString("N"));
        CopyFolder(paths.Root, Path.Combine(_stage, "data"));
        CopyFolder(paths.Plans, Path.Combine(_stage, "plans"));
        CopyFolder(paths.Projects, Path.Combine(_stage, "projects"));
        Fixture = new ShellFixture(DateTimeOffset.Now, _stage, Durability.Deferred);
        string linksFile = Path.Combine(Fixture.Folders.Data, "links.json");

        if (File.Exists(linksFile))
        {
            LinkBook links = new(new LinkStateStore(linksFile), Fixture.Clock);
            Shell.Chains = new ChainsViewModel(links, () => [.. Shell.Board.Cards], () => "briefs", () => { }, _ => { });
        }

        Window = new StandInWindow(Fixture.Dispatcher);
        Window.Run(Shell.Refresh);
        Settle();
    }

    public ShellFixture Fixture { get; }

    public ShellViewModel Shell => Fixture.Shell;

    /// <summary>The test's thread, as the window's.</summary>
    public StandInWindow Window { get; }

    public void Settle()
    {
        Stopwatch waited = Stopwatch.StartNew();
        Window.Settle(TimeSpan.FromMilliseconds(500));

        // Reading the project files can outlast any quiet spell, so the busy line decides when it is done.
        while (Shell.BusyLine.IsBusy)
        {
            if (waited.Elapsed > ReadLimit)
            {
                throw new TimeoutException($"The shell was still busy after {ReadLimit}: {Shell.BusyLine.Text}");
            }

            Window.Settle(TimeSpan.FromMilliseconds(100));
        }
    }

    public void Dispose()
    {
        Fixture.Dispose();
        Directory.Delete(_stage, recursive: true);
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);

        foreach (string file in Directory.EnumerateFiles(from))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }

        foreach (string folder in Directory.EnumerateDirectories(from))
        {
            CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
        }
    }
}
