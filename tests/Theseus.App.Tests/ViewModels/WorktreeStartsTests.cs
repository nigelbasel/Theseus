using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Worktrees;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// A start's worktrees made off the window's thread: the caller returns at once and the cards launch once git is done; a
/// start counted as soon as it returns makes them in place; a card still being made ready is not started twice; and a
/// git failure launches nothing and says why.
/// </summary>
[TestFixture]
public class WorktreeStartsTests
{
    private readonly List<string> _said = [];
    private readonly List<string> _failures = [];
    private readonly List<(string Key, string Why)> _heldBack = [];
    private readonly List<(string Key, string Why)> _refused = [];
    private readonly List<IReadOnlyList<Workstream>> _launched = [];
    private TaskCompletionSource _gitDone = null!;
    private WorktreeStarts _starts = null!;

    [SetUp]
    public void SetUp()
    {
        _said.Clear();
        _failures.Clear();
        _launched.Clear();
        _heldBack.Clear();
        _refused.Clear();
        _gitDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _starts = new WorktreeStarts(() => new RefusingGit(), workstream => new WorktreeRequest(workstream.Key, null, null, null,
            "Project", null, null, null), (card, why) => _heldBack.Add((card.Key, why)), (card, why) => _refused.Add((card.Key, why)))
        {
            OffThread = async (_, prepare) =>
            {
                await _gitDone.Task;

                return prepare();
            },
            IsUnderWay = key => key == "a",
        };
    }

    [Test]
    public void AStartWhoseGitIsSlow_ReturnsAtOnce_AndLaunchesOnceGitIsDone()
    {
        _starts.Start([Card("a")], inPlace: false, _said.Add, _failures.Add, Launch);

        Assert.That(_launched, Is.Empty);
        Assert.That(_said, Has.One.StartsWith("Making the worktrees for a"));

        _gitDone.SetResult();

        Assert.That(() => _launched, Has.Count.EqualTo(1).After(5000, 20));
        Assert.That(_launched[0].Single().Key, Is.EqualTo("a"));
    }

    [Test]
    public void WorktreesBeingMade_AreOnTheBusyLine_UntilTheyAre()
    {
        BusyLineViewModel busy = new BusyLineViewModel();
        _starts.Busy = busy.Begin;
        List<string> changed = [];
        _starts.Changed = changed.Add;

        _starts.Start([Card("a")], inPlace: false, _said.Add, _failures.Add, Launch);

        Assert.That(busy.Text, Is.EqualTo("Making the worktrees for a…"));
        Assert.That(_starts.IsMaking("a"), Is.True);
        Assert.That(changed, Is.EqualTo(new[] { "a" }));

        _gitDone.SetResult();

        Assert.That(() => busy.IsBusy, Is.False.After(5000, 20));
        Assert.That(_starts.IsMaking("a"), Is.False);
        Assert.That(changed, Is.EqualTo(new[] { "a", "a" }));
    }

    [Test]
    public void AStartCountedAsSoonAsItReturns_MakesItsWorktreesInPlace()
    {
        _starts.Start([Card("a")], inPlace: true, _said.Add, _failures.Add, Launch);

        Assert.That(_launched, Has.Count.EqualTo(1));
        Assert.That(_said, Is.Empty);
    }

    [Test]
    public void ACardStillBeingMadeReady_IsNotStartedASecondTime()
    {
        _starts.Start([Card("a")], inPlace: false, _said.Add, _failures.Add, Launch);
        _starts.Start([Card("a")], inPlace: false, _said.Add, _failures.Add, Launch);

        Assert.That(_said, Has.One.Contains("is already starting"));

        _gitDone.SetResult();

        Assert.That(() => _launched, Has.Count.EqualTo(1).After(5000, 20));
        Assert.That(_launched, Has.Count.EqualTo(1));
    }

    [Test]
    public void AGitFailure_LaunchesNothing_SaysWhy_AndTheCardCanBeStartedAgain()
    {
        _gitDone.SetException(new IOException("the disk is full"));

        _starts.Start([Card("a")], inPlace: false, _said.Add, _failures.Add, Launch);

        Assert.That(() => _failures, Has.One.Contains("the disk is full").After(5000, 20));
        Assert.That(_launched, Is.Empty);

        _starts.Start([Card("a")], inPlace: true, _said.Add, _failures.Add, Launch);

        Assert.That(_launched, Has.Count.EqualTo(1));
    }

    [Test]
    public void ACardPausedWhileItsWorktreesWereMade_IsNotLaunched_AndSaysWhy()
    {
        _starts.WhyNotNow = card => card.Key == "a" ? "it was paused or blocked meanwhile" : null;

        _starts.Start([Card("a"), Card("b")], inPlace: false, _said.Add, _failures.Add, Launch);
        _gitDone.SetResult();

        Assert.That(() => _launched, Has.Count.EqualTo(1).After(5000, 20));
        Assert.That(_launched[0].Select(card => card.Key), Is.EqualTo(new[] { "b" }));
        Assert.That(_failures, Has.One.Contains("a was not started once its worktrees were made: it was paused or blocked meanwhile"));
        Assert.That(_heldBack, Is.EqualTo(new[] { ("a", "it was paused or blocked meanwhile") }));
        Assert.That(_refused, Is.Empty);
    }

    [Test]
    public void OfTwoCards_OneAlreadyStarting_IsSaid_AndTheOtherStarts()
    {
        _starts.Start([Card("a")], inPlace: false, _said.Add, _failures.Add, Launch);
        _said.Clear();

        _starts.Start([Card("a"), Card("b")], inPlace: true, _said.Add, _failures.Add, Launch);

        Assert.That(_said, Has.One.EqualTo("a is already starting: its worktrees are being made."));
        Assert.That(_launched.Single().Select(card => card.Key), Is.EqualTo(new[] { "b" }));
    }

    [Test]
    public void AnUnexpectedFailure_IsSaid_NotLost()
    {
        _gitDone.SetException(new ArgumentException("a path git would not take"));

        _starts.Start([Card("a")], inPlace: false, _said.Add, _failures.Add, Launch);

        Assert.That(() => _failures, Has.One.Contains("a path git would not take").After(5000, 20));
        Assert.That(_refused, Is.EqualTo(new[] { ("a", "a path git would not take") }));
    }

    [Test]
    public void ALaunchThatFailsPartWay_CallsRefusedOnlyTheCardsNotUnderWay()
    {
        _starts.Start([Card("a"), Card("b")], inPlace: false, _said.Add, _failures.Add, (_, _) => throw new InvalidOperationException("the second one failed"));
        _gitDone.SetResult();

        Assert.That(() => _failures, Has.One.Contains("the second one failed").After(5000, 20));
        Assert.That(_refused, Is.EqualTo(new[] { ("b", "the second one failed") }));
    }

    private void Launch(IReadOnlyList<Workstream> workstreams, IReadOnlyList<WorktreePreparation?> prepared)
    {
        lock (_launched)
        {
            _launched.Add(workstreams);
        }
    }

    private static Workstream Card(string key) => new Workstream(key, key, "#C0392B", ColorIsManual: true, Path.GetTempPath(), [],
        "Carry on.", 1, "Today", IsBlocked: false, ReopenTomorrow: false, IsArchived: false, LastSessionId: null, [], null,
        DateTimeOffset.UtcNow);

    private sealed class RefusingGit : IGit
    {
        public GitResult Run(string workingDirectory, params string[] arguments) => new(1, string.Empty, "not a repository");
    }
}
