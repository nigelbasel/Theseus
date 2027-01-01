using Theseus.Launcher;
using Theseus.Model.Domain;
using Theseus.Model.Launching;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// A card whose listed folder no longer exists, such as a worktree removed after its branch merged, still starts: Claude Code
/// refuses to open with a folder that is not there, so the start leaves it out and says so on the card.
/// </summary>
[TestFixture]
public class MissingFolderStartTests
{
    private ShellFixture _fixture = null!;

    [SetUp]
    public void SetUp() => _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 31, 9, 0, 0, TimeSpan.Zero));

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void AFolderThatIsGone_IsLeftOutOfTheStart_AndTheCardSaysSo()
    {
        string work = _fixture.Card("merged");
        string kept = Directory.CreateDirectory(Path.Combine(work, "..", "kept")).FullName;
        string gone = Path.GetFullPath(Path.Combine(work, "..", "removed-worktree"));
        SessionPlan plan = _fixture.Shell.Board.Plans.TryRead("merged")!;
        _fixture.Shell.Board.Plans.Write("merged", plan with { AddDirs = [kept, gone] });
        _fixture.Shell.Reconcile.Run();

        LaunchSpec spec = InATab("merged");

        Assert.Multiple(() =>
        {
            Assert.That(spec.AddDirectories, Is.EqualTo(new[] { kept }));
            Assert.That(_fixture.Stores.CardEvents.For("merged").Select(each => (each.Kind, each.Text)),
                Has.Some.EqualTo((CardEventKind.FoldersLeftOut, $"Started without a folder that no longer exists: {gone}")));
        });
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
