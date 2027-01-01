using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Worktrees;

namespace Theseus.Tests.ViewModels;

/// <summary>A start left with no card to open still ends, so whoever asked for it hears.</summary>
[TestFixture]
public class EmptyStartsTests
{
    [Test]
    public void NoCardLeftToOpen_EndsAtOnce_AndNothingIsShownUnderWay()
    {
        BusyLineViewModel line = new();
        CardStarts starts = new(line) { OffThread = (_, open) => Task.FromResult(open()) };
        bool finished = false;

        starts.Run([], inPlace: false, _ => { }, (_, _) => { }, () => finished = true);

        Assert.That((finished, line.IsBusy), Is.EqualTo((true, false)));
    }

    [Test]
    public void TheSameCardStartedTwice_SaysSo_AndTheSecondStartEnds()
    {
        TaskCompletionSource<LaunchOutcome> opening = new();
        CardStarts starts = new(new BusyLineViewModel()) { OffThread = (_, _) => opening.Task };
        CardStart card = new(Card("first"), null, _ => new LaunchOutcome("session", null, null));
        List<string> said = [];
        bool finished = false;

        starts.Run([card], inPlace: false, _ => { }, (_, _) => { }, () => { });
        starts.Run([card], inPlace: false, said.Add, (_, _) => { }, () => finished = true);

        Assert.That((said.Single(), finished), Is.EqualTo(("first is already starting.", true)));
    }

    [Test]
    public void ACardWhoseWorktreesAreAlreadyBeingMade_EndsTheSecondStartWithTheReason()
    {
        TaskCompletionSource<IReadOnlyList<WorktreePreparation?>> making = new();
        WorktreeStarts starts = new(() => new NoGit(),
            workstream => new WorktreeRequest(workstream.Key, null, null, null, "Project", null, null, null), (_, _) => { }, (_, _) => { })
        {
            OffThread = (_, _) => making.Task,
        };
        List<string> failures = [];

        starts.Start([Card("first")], inPlace: false, _ => { }, _ => { }, (_, _) => { });
        starts.Start([Card("first")], inPlace: false, _ => { }, failures.Add, (_, _) => { });

        Assert.That(failures.Single(), Is.EqualTo("first is already starting: its worktrees are being made."));
    }

    private static Workstream Card(string key) =>
        new(key, key, "#208DD7", false, @"C:\work\" + key, [], "Carry on.", 0, "New", false, false, false, null, [], null, DateTimeOffset.UnixEpoch);

    private sealed class NoGit : IGit
    {
        public GitResult Run(string workingDirectory, params string[] arguments) => new(1, string.Empty, "not a repository");
    }
}
