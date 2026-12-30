using System.Diagnostics;
using Theseus.App.ViewModels;
using Theseus.Model.Links;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Performance;

/// <summary>
/// A shell over a copy of a data folder, its plans and its projects, with its links if it has any and no live session, refreshed
/// once and settled: a measurement may write to what it is given, so it is never given the fixture itself.
/// </summary>
internal sealed class StagedShell : IDisposable
{
    private static readonly TimeSpan ReadLimit = TimeSpan.FromMinutes(2);

    public StagedShell(DataFolderPaths paths)
    {
        Fixture = new ShellFixture(DateTimeOffset.Now, paths);
        string linksFile = Path.Combine(Fixture.Folders.Data, "links.json");

        if (File.Exists(linksFile))
        {
            Links = new LinkBook(new LinkStateStore(linksFile), Fixture.Clock);
            Shell.Chains = new ChainsViewModel(Links, () => [.. Shell.Board.Cards], () => "briefs", () => { }, _ => { });
        }

        Window = new StandInWindow(Fixture.Dispatcher);
        Window.Run(Shell.Refresh);
        Settle();
    }

    public ShellFixture Fixture { get; }

    public ShellViewModel Shell => Fixture.Shell;

    /// <summary>The links between its cards, if the folder has any.</summary>
    public LinkBook? Links { get; }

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

    public void Dispose() => Fixture.Dispose();
}
