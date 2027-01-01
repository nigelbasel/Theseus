using Theseus.App.ViewModels;
using Theseus.Model.Diagnostics;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// The refresh as a list of named steps: run in order, each timed as before, a projection-only rebuild that runs only
/// the projection steps, and a pass asked for during a pass merged into one more rather than nested.
/// </summary>
[TestFixture]
public sealed class ReconciliationTests
{
    private readonly List<string> _ran = [];
    private RecordingLog _log = new();

    [SetUp]
    public void SetUp()
    {
        _ran.Clear();
        _log = new RecordingLog();
    }

    [Test]
    public void Run_RunsEveryDueStepInOrder_AndTimesEachUnderARefreshPass()
    {
        Reconciliation reconcile = Of(Step("read"), Step("draw", projection: true), Step("skipped", isDue: () => false), Step("write"));

        reconcile.Run();

        Assert.Multiple(() =>
        {
            Assert.That(_ran, Is.EqualTo(new[] { "read", "draw", "write" }));
            Assert.That(_log.Passes, Is.EqualTo(new[] { "Refresh: read, draw, write" }));
        });
    }

    [Test]
    public void Rebuild_RunsTheProjectionStepsAlone_UnderARebuildPass()
    {
        Reconciliation reconcile = Of(Step("read"), Step("draw", projection: true), Step("write"), Step("redraw", projection: true));

        reconcile.Rebuild();

        Assert.Multiple(() =>
        {
            Assert.That(_ran, Is.EqualTo(new[] { "draw", "redraw" }));
            Assert.That(_log.Passes, Is.EqualTo(new[] { "Rebuild: draw, redraw" }));
        });
    }

    [Test]
    public void APassAskedForDuringAPass_RunsOnceAfterIt_NeverInsideIt()
    {
        Reconciliation? reconcile = null;
        int asked = 0;
        reconcile = Of(Step("read"), new ReconcileStep("asks", "Test", () =>
        {
            _ran.Add("asks");

            if (asked++ == 0)
            {
                reconcile!.Run();
                reconcile.Run();
                reconcile.Rebuild();
            }
        }), Step("write"));

        reconcile.Run();

        Assert.That(_ran, Is.EqualTo(new[] { "read", "asks", "write", "read", "asks", "write" }),
            "three asks during the first pass make one full pass after it");
    }

    [Test]
    public void RebuildsAskedForDuringAPass_MergeIntoOneRebuild()
    {
        Reconciliation? reconcile = null;
        int asked = 0;
        reconcile = Of(Step("read"), new ReconcileStep("draw", "Test", () =>
        {
            _ran.Add("draw");

            if (asked++ == 0)
            {
                reconcile!.Rebuild();
                reconcile.Rebuild();
            }
        }, isProjection: true));

        reconcile.Run();

        Assert.Multiple(() =>
        {
            Assert.That(_ran, Is.EqualTo(new[] { "read", "draw", "draw" }));
            Assert.That(_log.Passes, Is.EqualTo(new[] { "Refresh: read, draw", "Rebuild: draw" }));
        });
    }

    [Test]
    public void AStepThatThrows_EndsThePass_AndTheNextPassStillRuns()
    {
        bool fail = true;
        Reconciliation reconcile = Of(Step("read"), new ReconcileStep("breaks", "Test", () =>
        {
            if (fail)
            {
                throw new InvalidOperationException("broken");
            }

            _ran.Add("breaks");
        }));

        Assert.Throws<InvalidOperationException>(reconcile.Run);
        fail = false;
        reconcile.Run();

        Assert.That(_ran, Is.EqualTo(new[] { "read", "read", "breaks" }));
    }

    [Test]
    public async Task RunInBackground_PreparesReadsAndApplies_EachReadingStepInOrder()
    {
        Reconciliation reconcile = new([Reading("board"), Step("draw", projection: true)],
            () => new StepTimer(TimeProvider.System, _log), (_, read) => Task.FromResult(read()));

        await reconcile.RunInBackground();

        Assert.Multiple(() =>
        {
            Assert.That(_ran, Is.EqualTo(new[] { "prepare board", "read board", "apply board", "draw" }));
            Assert.That(_log.Passes, Is.EqualTo(new[] { "Background refresh: board (read), board, draw, on the window's thread" }));
        });
    }

    [Test]
    public async Task APassRunInPlaceWhileReading_StopsTheBackgroundPass_SinceWhatItReadIsOlder()
    {
        TaskCompletionSource gate = new();
        Reconciliation reconcile = new([Reading("board"), Step("draw")], () => new StepTimer(TimeProvider.System, _log), Held(gate));

        Task background = reconcile.RunInBackground();
        reconcile.Run();
        gate.SetResult();
        await background;

        Assert.That(_ran, Is.EqualTo(new[] { "prepare board", "prepare board", "read board", "apply board", "draw", "read board" }),
            "the pass in place reads and applies; the background read that finishes after it is never applied");
    }

    [Test]
    public async Task AsksDuringABackgroundPass_MergeIntoOneMorePass()
    {
        TaskCompletionSource gate = new();
        Reconciliation reconcile = new([Reading("board")], () => new StepTimer(TimeProvider.System, _log), Held(gate));

        Task first = reconcile.RunInBackground();
        Task second = reconcile.RunInBackground();
        Task third = reconcile.RunInBackground();
        gate.SetResult();
        await Task.WhenAll(first, second, third);

        Assert.That(_log.Passes, Has.Count.EqualTo(2), "three asks make the pass under way and one more");
    }

    [Test]
    public async Task UnderPressure_ThePassesKeepTheirGap_AndAsksMeanwhileMergeIntoOne()
    {
        Reconciliation reconcile = new([Reading("board")], () => new StepTimer(TimeProvider.System, _log), (_, read) => Task.FromResult(read()))
        {
            Gap = () => TimeSpan.FromMilliseconds(300),
        };

        await reconcile.RunInBackground();
        System.Diagnostics.Stopwatch since = System.Diagnostics.Stopwatch.StartNew();
        Task second = reconcile.RunInBackground();
        Task third = reconcile.RunInBackground();
        Task fourth = reconcile.RunInBackground();
        await Task.WhenAll(second, third, fourth);

        Assert.Multiple(() =>
        {
            Assert.That(since.Elapsed, Is.GreaterThanOrEqualTo(TimeSpan.FromMilliseconds(250)));
            Assert.That(_log.Passes, Has.Count.EqualTo(2), "the three asks within the gap make one pass");
        });
    }

    [Test]
    public async Task UnderPressure_ACommandsAsk_DoesNotWaitOutTheGap()
    {
        Reconciliation reconcile = new([Reading("board")], () => new StepTimer(TimeProvider.System, _log), (_, read) => Task.FromResult(read()))
        {
            Gap = () => TimeSpan.FromSeconds(30),
        };

        await reconcile.RunInBackground();
        Task watcher = reconcile.RunInBackground();
        Task command = reconcile.RunInBackground(afterAChange: true);

        Task both = Task.WhenAll(watcher, command);

        Assert.That(await Task.WhenAny(both, Task.Delay(TimeSpan.FromSeconds(5))), Is.SameAs(both), "the command's pass ran at once");
        Assert.That(_log.Passes, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task AnAskDuringABackgroundPass_IsAnsweredOnlyOnceThePassAfterItHasApplied()
    {
        TaskCompletionSource gate = new();
        Reconciliation reconcile = new([Reading("board")], () => new StepTimer(TimeProvider.System, _log), Held(gate));

        Task first = reconcile.RunInBackground();
        Task second = reconcile.RunInBackground();

        Assert.That(second.IsCompleted, Is.False, "what the asker changed is read only by the pass after the one under way");

        gate.SetResult();
        await Task.WhenAll(first, second);

        Assert.That(_ran, Is.EqualTo(new[] { "prepare board", "read board", "apply board", "prepare board", "read board", "apply board" }));
    }

    [Test]
    public async Task ABackgroundReading_IsShownByItsStepsName_WhileItReads()
    {
        TaskCompletionSource gate = new();
        List<string> shown = [];
        Reconciliation reconcile = new([Reading("board"), Reading("projects")], () => new StepTimer(TimeProvider.System, _log), Held(gate))
        {
            ShowReading = step =>
            {
                shown.Add($"+{step}");

                return new BusyScope(null, () => shown.Add($"-{step}"));
            },
        };

        Task pass = reconcile.RunInBackground();
        List<string> whileReading = [.. shown];
        gate.SetResult();
        await pass;

        Assert.Multiple(() =>
        {
            Assert.That(whileReading, Is.EqualTo(new[] { "+board" }));
            Assert.That(shown, Is.EqualTo(new[] { "+board", "-board", "+projects", "-projects" }));
        });
    }

    [Test]
    public async Task ACommandsAsk_DropsTheReadUnderWay_SinceItIsOlderThanWhatTheCommandWrote()
    {
        TaskCompletionSource gate = new();
        Reconciliation reconcile = new([Reading("board")], () => new StepTimer(TimeProvider.System, _log), Held(gate));

        Task first = reconcile.RunInBackground();
        Task command = reconcile.RunInBackground(afterAChange: true);
        gate.SetResult();
        await Task.WhenAll(first, command);

        Assert.That(_ran, Is.EqualTo(new[] { "prepare board", "read board", "prepare board", "read board", "apply board" }),
            "the read under way is never applied; the pass after the command's ask is");
    }

    [Test]
    public async Task ARefreshAskedForWhileApplying_RunsAsOneMoreBackgroundPass()
    {
        Reconciliation? reconcile = null;
        int applied = 0;
        reconcile = new([new ReadingStep("board", "Test", () => () => () =>
        {
            if (applied++ == 0)
            {
                reconcile!.Run();
            }
        })], () => new StepTimer(TimeProvider.System, _log), (_, read) => Task.FromResult(read()));

        await reconcile.RunInBackground();

        Assert.That(_log.Passes, Has.Count.EqualTo(2).And.All.StartWith("Background refresh"));
    }

    private static Func<BusyScope, Func<Action>, Task<Action>> Held(TaskCompletionSource gate)
    {
        bool first = true;

        return (_, read) =>
        {
            if (!first)
            {
                return Task.FromResult(read());
            }

            first = false;

            return gate.Task.ContinueWith(_ => read(), TaskScheduler.Default);
        };
    }

    private ReadingStep Reading(string name) => new(name, "Test", () =>
    {
        _ran.Add($"prepare {name}");

        return () =>
        {
            _ran.Add($"read {name}");

            return () => _ran.Add($"apply {name}");
        };
    });

    private Reconciliation Of(params IReconcileStep[] steps) =>
        new(steps, () => new StepTimer(TimeProvider.System, _log));

    private ReconcileStep Step(string name, bool projection = false, Func<bool>? isDue = null) =>
        new(name, "Test", () => _ran.Add(name), projection, isDue);

    private sealed class RecordingLog : IStepLog
    {
        public List<string> Passes { get; } = [];

        public void Step(string? pass, StepTime step)
        {
        }

        public void Pass(string pass, TimeSpan took, IReadOnlyList<StepTime> steps) =>
            Passes.Add($"{pass}: {string.Join(", ", steps.Select(step => step.Name))}");

        public void Stall(TimeSpan lag, StepTime? step)
        {
        }
    }
}
