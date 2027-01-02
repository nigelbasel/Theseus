using System.Diagnostics;
using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Worktrees;
using Theseus.Tests.ViewModels;
using Theseus.Tests.Worktrees;

namespace Theseus.Tests.Performance;

/// <summary>
/// A shell over a copy of a data folder, its plans and its projects, with its links if it has any and no live session, refreshed
/// once and settled: a measurement may write to what it is given, so it is never given the fixture itself.
/// </summary>
internal sealed class StagedShell : IDisposable
{
    private static readonly TimeSpan ReadLimit = TimeSpan.FromMinutes(2);

    private static readonly TimeSpan ChangeLimit = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan UntoldQuiet = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan ToldQuiet = TimeSpan.FromMilliseconds(100);
    private ScratchRepos? _repos;

    /// <param name="paths">The folder it is a copy of.</param>
    /// <param name="leftStopping">A session an earlier run had asked to stop, and left before it did.</param>
    public StagedShell(DataFolderPaths paths, string? leftStopping = null)
    {
        Fixture = new ShellFixture(DateTimeOffset.Now, paths, leftStopping);
        int windows = Environment.CurrentManagedThreadId;
        OffWindow = new SavesOffWindow(() => Environment.CurrentManagedThreadId == windows, Shell.BusyLine.Work);
        Fixture.Stores.SaveWith(OffWindow);
        Fixture.Stores.ReadAhead();
        string linksFile = Path.Combine(Fixture.Folders.Data, "links.json");

        if (File.Exists(linksFile))
        {
            Links = new LinkBook(new LinkStateStore(linksFile), Fixture.Clock);
            OffWindow.Take(Links.Saves, "Saving the links…");
            Shell.Chains = new ChainsViewModel(Links, () => [.. Shell.Board.Cards], () => "briefs", () => { }, _ => { });
        }

        Window = new StandInWindow(Fixture.Dispatcher);
        Window.Run(Shell.Refresh);
        Settle();
    }

    public ShellFixture Fixture { get; }

    public ShellViewModel Shell => Fixture.Shell;

    /// <summary>Saves what a press changes in the background, as the app does.</summary>
    public SavesOffWindow OffWindow { get; }

    /// <summary>The links between its cards, if the folder has any.</summary>
    public LinkBook? Links { get; }

    /// <summary>The test's thread, as the window's.</summary>
    public StandInWindow Window { get; }

    /// <summary>Its background work, once that is told of; until then only a quiet spell says it is over.</summary>
    public BackgroundWork? Background { get; set; }

    /// <summary>What the busy line names while a state holds work open for a command to end, such as a download to cancel; settling does not wait for it until that command is pressed.</summary>
    public string? HeldOpen { get; set; }

    public void Settle() => Settle(Background is null ? UntoldQuiet : ToldQuiet);

    /// <summary>Settles after a press, long enough for work it set going that nothing tells of, such as a watched folder's change.</summary>
    public void SettleAfterPress() => Settle(UntoldQuiet + ToldQuiet);

    private void Settle(TimeSpan quiet)
    {
        Stopwatch waited = Stopwatch.StartNew();
        Window.Settle(quiet);

        // Reading the project files can outlast any quiet spell, so the busy line decides when it is done.
        while ((Shell.BusyLine.IsBusy && Shell.BusyLine.Text != HeldOpen) || Background is { IsUnderWay: true })
        {
            if (waited.Elapsed > ReadLimit)
            {
                throw new TimeoutException($"The shell was still busy after {ReadLimit}: {Shell.BusyLine.Text}");
            }

            Window.Settle(ToldQuiet);
        }
    }

    /// <summary>Settles until the board shows what a file just changed says: the folder's watcher gathers changes before it tells of them.</summary>
    public void SettleUntil(Func<bool> isShown, string what)
    {
        Stopwatch waited = Stopwatch.StartNew();

        while (!isShown())
        {
            if (waited.Elapsed > ChangeLimit)
            {
                throw new TimeoutException($"After {ChangeLimit} the board still did not show {what}.");
            }

            Settle();
        }
    }

    /// <summary>Makes the worktrees a card's row names, with real git, which the shell then runs too, watched.</summary>
    public void MakeWorktrees(Workstream card)
    {
        if (_repos is null)
        {
            _repos = new ScratchRepos();
            _repos.Repo("a-repo");
            Shell.Git = Fixture.Reads.Over(_repos.Git);
            Fixture.Settings.Settings = Fixture.Settings.Settings with { ClonesFolder = _repos.Clones, WorktreesFolder = _repos.Worktrees };
        }

        WorktreePreparation made = new WorktreePreparer(_repos.Git).Prepare(Shell.WorktreeRequestFor(card)!);
        Assert.That((made.Refusal, made.Repos.Count), Is.EqualTo(((string?)null, 1)));
    }

    public void Dispose()
    {
        Fixture.Dispose();
        _repos?.Dispose();
    }
}
