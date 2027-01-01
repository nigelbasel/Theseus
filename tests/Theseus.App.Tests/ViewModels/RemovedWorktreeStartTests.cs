using System.ComponentModel;
using Theseus.Launcher;
using Theseus.Model.Domain;
using Theseus.Model.Launching;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// A worktree removed from a folder that still holds the card's other worktrees: the card starts in that folder as before,
/// its opening lists only the worktrees still there, and its history says which one was left out, once the start has gone through.
/// </summary>
[TestFixture]
public class RemovedWorktreeStartTests
{
    private ShellFixture _fixture = null!;
    private string _kept = null!;
    private string _gone = null!;
    private string _holder = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 31, 9, 0, 0, TimeSpan.Zero));
        string work = _fixture.Card("merged");
        string trees = Directory.CreateDirectory(Path.Combine(work, "..", "..", "trees")).FullName;
        _holder = Directory.CreateDirectory(Path.Combine(trees, "merged")).FullName;
        _kept = Directory.CreateDirectory(Path.Combine(_holder, "kept-repo")).FullName;
        _gone = Path.Combine(_holder, "removed-repo");
        _fixture.Settings.Settings = _fixture.Settings.Settings with { WorktreesFolder = trees };
        SessionPlan plan = _fixture.Shell.Board.Plans.TryRead("merged")!;
        _fixture.Shell.Board.Plans.Write("merged", plan with { AddDirs = [_kept, _gone] });
        _fixture.Shell.Reconcile.Run();
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void AWorktreeGoneFromTheFolderThatHoldsThem_IsNotInTheOpening_AndTheCardSaysSo()
    {
        LaunchSpec spec = InATab("merged");

        Assert.Multiple(() =>
        {
            Assert.That(spec.WorkingDirectory, Is.EqualTo(_holder));
            Assert.That(spec.Prompt, Does.Contain($"- {_kept}").And.Not.Contain(_gone));
            Assert.That(_fixture.Stores.CardEvents.For("merged").Select(each => (each.Kind, each.Text)),
                Has.Some.EqualTo((CardEventKind.FoldersLeftOut, $"Started without a folder that no longer exists: {_gone}")));
        });
    }

    [Test]
    public void AStartTheTerminalRefuses_SaysNothingOfTheFoldersLeftOut()
    {
        SessionPlan plan = _fixture.Shell.Board.Plans.TryRead("merged")!;
        _fixture.Shell.Board.Plans.Write("merged", plan with { AddDirs = [Path.Combine(_holder, "..", "..", "elsewhere-removed")] });
        _fixture.Shell.Reconcile.Run();
        _fixture.Processes.Refuses = new Win32Exception("The terminal is not there.");

        _fixture.Launcher.Launch(_fixture.Shell.Board.Card("merged")!.Workstream);

        Assert.That(_fixture.Stores.CardEvents.For("merged").Select(each => each.Kind), Has.None.EqualTo(CardEventKind.FoldersLeftOut));
    }

    // Redeems the start's ticket as the tab's own launcher does.
    private LaunchSpec InATab(string key)
    {
        _fixture.Launcher.Launch(_fixture.Shell.Board.Card(key)!.Workstream);
        string[] arguments = [.. _fixture.Processes.Started.Last().Arguments];
        using LauncherPipeClient tab = LauncherPipeClient.Connect(arguments[Array.IndexOf(arguments, "--pipe") + 1], TimeSpan.FromSeconds(10));

        return tab.Redeem(arguments[Array.IndexOf(arguments, "--ticket") + 1], Environment.ProcessId)
               ?? throw new AssertionException($"{key}'s tab was given nothing to run");
    }
}
