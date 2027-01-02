using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Projects.UseCases;
using Theseus.Model.Worktrees;

namespace Theseus.App.Services;

/// <summary>
/// Review and tests on every coding step, run from the MCP server's threads: when a step says it is ready, the next pass
/// starts; when both halves of a pass are in, the step is told what comes next. Git runs here, off the window's thread;
/// the cards and their records are touched on it, queued there so that no thread ever waits for the window.
/// </summary>
public sealed class StepChecks
{
    private const string LookingAtChecks = "Looking at the checks of finished steps…";
    private static readonly TimeSpan HoldoutLook = TimeSpan.FromMilliseconds(250);
    private readonly Func<string, CheckStepFacts?> _stepOf;
    private readonly Func<string, string?> _holdOf;
    private readonly Func<string, string> _holdoutFolderOf;
    // A telling that keeps failing is not tried for ever, since each try may tell the lead again.
    private const int TellTries = 3;

    private const string StillClosing = "the tests of its last pass are still closing";

    private readonly StepCheckRecordBook _records;
    private readonly ICheckCards _cards;
    private readonly Func<string, string?> _codeOf;
    private readonly IScratchWorktrees _scratch;
    private readonly ICheckLog _log;
    private readonly IWindowThread _window;
    private readonly RefreshBatch _refreshes;
    private readonly Func<string> _codingRules;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _turns = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, bool> _finished = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, int> _failedTells = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, int> _commitsSince = new(StringComparer.OrdinalIgnoreCase);
    private int _isLooking;

    /// <summary>Creates the checks.</summary>
    /// <param name="stepOf">A building card's coding step, by key, or null for any other card. Called off the window's thread.</param>
    /// <param name="holdOf">What holds a card's checks now, in words naming the card or its project, or null when nothing does. On the window's thread.</param>
    /// <param name="holdoutFolderOf">A building card's project's holdout folder, by the card's key, or empty when it has none.</param>
    /// <param name="records">Every step's check records.</param>
    /// <param name="cards">The board's Review and Tests cards. On the window's thread.</param>
    /// <param name="codeOf">A building card's own git worktree, by key, or null when it has none.</param>
    /// <param name="scratch">The steps' scratch worktrees, made for each pass's Tests card and removed when the pass is in and the card's session has ended.</param>
    /// <param name="log">Where what the checks did is said.</param>
    /// <param name="window">The window's thread.</param>
    /// <param name="refreshes">The board's refresh, run once for a whole pass's start.</param>
    /// <param name="codingRules">The coding rules of the method in use, read off the window's thread.</param>
    public StepChecks(Func<string, CheckStepFacts?> stepOf, Func<string, string?> holdOf, Func<string, string> holdoutFolderOf,
        StepCheckRecordBook records, ICheckCards cards, Func<string, string?> codeOf, IScratchWorktrees scratch, ICheckLog log,
        IWindowThread window, RefreshBatch refreshes, Func<string> codingRules)
    {
        _codingRules = codingRules;
        _log = log;
        _codeOf = codeOf;
        _scratch = scratch;
        _stepOf = stepOf;
        _holdOf = holdOf;
        _holdoutFolderOf = holdoutFolderOf;
        _records = records;
        _cards = cards;
        _window = window;
        _refreshes = refreshes;
    }

    /// <summary>Shows the work named as under way until disposed, on the window's thread. Unset, nothing is shown.</summary>
    public Func<string, IDisposable>? Busy { get; set; }

    /// <summary>Runs what is done in the background, named on the busy line; set by the app.</summary>
    public ShownWork Work { get; init; } = ShownWork.Unshown;

    /// <summary>What a step's change did to its tests. Called off the window's thread. Unset, no pass is given it.</summary>
    public Func<CheckStepFacts, TestComparison>? TestChangesOf { get; init; }

    /// <summary>The spec the owner accepted for a step. Called off the window's thread. Unset, a review is told of none.</summary>
    public Func<CheckStepFacts, SpecForReview>? SpecOf { get; init; }

    /// <summary>Why a step's work is over, or null while it goes on. Called off the window's thread. Unset, no step's is.</summary>
    public Func<CheckStepFacts, FinishedStep?>? FinishedOf { get; set; }

    /// <summary>Whether a step's Review or Tests card, or for no role its building card, is running, starting or queued, by the building card's key. On the window's thread.</summary>
    public Func<string, WorkstreamRole, bool>? IsBeingChecked { get; set; }

    /// <summary>
    /// Why a building card's project's holdout folder cannot be given yet, or null when it can, or when it has none. A pass waits for it,
    /// since a Tests card given no folder is told there are no hidden scenarios. Called off the window's thread. Unset, none is waited for.
    /// </summary>
    public Func<string, string?>? HoldoutWaitOf { get; init; }

    /// <summary>How long a pass waits for the holdout folder before it is not started, saying why.</summary>
    public TimeSpan HoldoutPatience { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary>How long a pass waits for the tests of the last one to close, which record their result just before they end.</summary>
    public TimeSpan ClosingPatience { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Whether the board shows its archive, so no current card can be told anything or seen to run: no result is told and
    /// nothing closed until it shows them again. On the window's thread. Unset, it never does.
    /// </summary>
    public Func<bool>? IsArchiveShown { get; set; }

    /// <summary>How many commits a step's worktree has had since a commit, by the building card's key, or null when not known. Called off the window's thread. Unset, none is known.</summary>
    public Func<string, string, int?>? CommitsSinceOf { get; set; }

    /// <summary>How many commits a step that gave up had had since its last pass when it was last looked at, or null. From any thread.</summary>
    public int? CommitsSinceLastPass(string builder) => _commitsSince.TryGetValue(builder, out int count) ? count : null;

    /// <summary>Whether a step's work was over when it was last looked at, so nothing is asked of the owner about its checks. From any thread.</summary>
    public bool IsFinished(string builder) => _finished.ContainsKey(builder);

    /// <summary>A building card said its change is ready: the next pass of its review and tests starts, in the background.</summary>
    /// <param name="builder">The building card's key.</param>
    /// <param name="onlyIfNeverChecked">Whether only a step never checked is started, as its report arriving asks.</param>
    public Task Asked(string builder, bool onlyIfNeverChecked) => Background(builder, async () =>
    {
        if (_stepOf(builder) is not { } step)
        {
            return;
        }

        if (await _window.Run(() => _holdOf(builder)) is { } hold)
        {
            _log.Did(builder, $"not started: {hold}");

            return;
        }

        CheckHistory before = _records.Of(step.RecordsFolder).Read();

        if (before.IsUntold)
        {
            await ActOnFinishedPass(step);

            return;
        }

        bool newPass = !before.IsUnderway && !(onlyIfNeverChecked && before.HasAny);

        if (!(onlyIfNeverChecked && before.HasAny) && await HoldoutStillWaitedFor(builder) is { } why)
        {
            _log.Did(builder, $"not started: {why}");

            return;
        }

        string code = _codeOf(builder) ?? string.Empty;
        CheckStepFacts facts = step with { HoldoutFolder = _holdoutFolderOf(builder), Worktree = code, Scratch = code.Length == 0 ? string.Empty : _scratch.FolderOf(builder) };

        // A stopped session may have left its copy at another commit, or changed, so a pass resumed makes it afresh. Tests of a
        // pass under way that are still running go on in theirs, and are not started again in it should they end meanwhile.
        bool testsAreMissing = before.Current is { Tests: null } && !onlyIfNeverChecked;

        if (code.Length > 0 && testsAreMissing && await _window.Run(() => IsTesting(builder)))
        {
            facts = facts with { NoScratchBecause = StillClosing };
        }
        else if (code.Length > 0 && (newPass || testsAreMissing))
        {
            facts = facts with { NoScratchBecause = await MakeScratch(step, code) };
        }

        bool reviewIsMissing = before.Current is { Review: null } && !onlyIfNeverChecked
            && !await _window.Run(() => IsBeingChecked?.Invoke(builder, WorkstreamRole.Reviewer) == true);

        if (newPass || reviewIsMissing)
        {
            facts = facts with { TestChanges = TestChangesOf is { } changesOf ? await ComparedTests(facts with { Compared = before.Compared }, changesOf) : null, Spec = SpecOf?.Invoke(facts) ?? SpecForReview.None };
        }

        // With the archive shown its card is out of sight, not held, and dropping the pass here would leave nothing to ask for it again.
        if (await _window.Run(() => CannotSeeCards() ? null : _holdOf(builder)) is { } heldSince)
        {
            _log.Did(builder, $"not started: {heldSince}");
            await RemoveScratch(builder);

            return;
        }

        string codingRules = _codingRules();
        string said = await _window.Run(() => _refreshes.Once(() => new StepCheckStart(_cards, _records.Of, codingRules).Run(facts, onlyIfNeverChecked)));
        _log.Did(builder, said);
    }, removeScratchOnFailure: true);

    /// <summary>
    /// What would keep the lead's choice for a building card from being carried out, by the card's key, as the owner's same choice
    /// is kept: the project stopped, the owner's own pause, or a session still closing. On the window's thread. Unset, nothing does.
    /// </summary>
    public Func<string, LeadChecksChoice, string?>? LeadHoldOf { get; set; }

    /// <summary>
    /// The project's lead decides what happens to a step whose review and tests did not settle, on the window's thread; what came
    /// of it. When it runs them again, the next pass starts in the background.
    /// </summary>
    /// <param name="caller">The card that decides, which must be the project's lead.</param>
    /// <param name="builder">The building card's key.</param>
    /// <param name="choice">What the lead decides.</param>
    /// <param name="words">The lead's note or reason.</param>
    /// <param name="ownersAnswer">The owner's answer, given in the lead's tab, to what the lead asked him; empty when there is none.</param>
    public async Task<Theseus.Model.Mcp.ProjectToolOutcome> LeadSettles(string caller, string builder, LeadChecksChoice choice, string words, string ownersAnswer)
    {
        if (_stepOf(builder) is not { } step)
        {
            return Theseus.Model.Mcp.ProjectToolOutcome.Refused($"{builder} is not a coding step in a project that can be read just now.");
        }

        Theseus.Model.Mcp.ProjectToolOutcome outcome = await _window.Run(() =>
        {
            LeadSettlesChecks lead = new LeadSettlesChecks(_cards, _records.Of);

            if (lead.WhyNot(step, caller, choice, words, ownersAnswer) is { } why)
            {
                return Theseus.Model.Mcp.ProjectToolOutcome.Refused(why);
            }

            if (LeadHoldOf?.Invoke(builder, choice) is { } hold)
            {
                return Theseus.Model.Mcp.ProjectToolOutcome.Refused($"Nothing was changed: {hold}");
            }

            LeadSettlement settled = _refreshes.Once(() => lead.Run(step, choice, words, ownersAnswer));
            _log.Did(builder, $"the project's lead chose {choice}{(words.Length > 0 ? $": {words}" : string.Empty)}"
                + $"{(ownersAnswer.Length > 0 ? $", on the owner's answer: {ownersAnswer}" : string.Empty)}{(settled.IsRefused ? ", which changed nothing" : string.Empty)}");

            return new Theseus.Model.Mcp.ProjectToolOutcome(settled.Text, settled.IsRefused);
        });

        if (choice == LeadChecksChoice.RunAgain && !outcome.IsError)
        {
            _ = Asked(builder, onlyIfNeverChecked: false);
        }

        return outcome;
    }

    /// <summary>Both halves of a pass are in: the building card is told to finish, what to fix, or is paused, in the background.</summary>
    public Task PassFinished(string builder) => Background(builder, async () =>
    {
        if (_stepOf(builder) is not { } step)
        {
            await RemoveScratch(builder);
        }
        else if (_records.Of(step.RecordsFolder).Read().IsUntold)
        {
            await ActOnFinishedPass(step);
        }
    }, removeScratchOnFailure: true);

    // The step hears the result first, so a scratch worktree that cannot be removed never keeps it from being told.
    private async Task ActOnFinishedPass(CheckStepFacts step)
    {
        if (await _window.Run(CannotSeeCards))
        {
            return;
        }

        FinishedStep? finished = FinishedOf?.Invoke(step);
        LookForCommits(step.Builder, step);

        if (await Told(step, finished) is not { } history)
        {
            return;
        }

        _log.Did(step.Builder, $"pass {history.Passes.Count} is in: {history.Summary}");
        await RemoveScratch(step.Builder);
    }

    private async Task<CheckHistory?> Told(CheckStepFacts step, FinishedStep? finished)
    {
        try
        {
            CheckHistory? history = await _window.Run(() => CannotSeeCards() ? null : new StepCheckEnd(_cards, _records.Of).Run(step, finished));
            _failedTells.TryRemove(step.Builder, out _);

            return history;
        }
        catch
        {
            _failedTells.AddOrUpdate(step.Builder, 1, (_, tries) => tries + 1);

            throw;
        }
    }

    private bool CannotBeTold(string builder) => _failedTells.GetValueOrDefault(builder) >= TellTries;

    private bool CannotSeeCards() => IsArchiveShown?.Invoke() == true;

    // The Tests card's session holds the scratch worktree open until it ends, so one still running keeps it for the next look.
    private async Task RemoveScratch(string builder)
    {
        if (!await _window.Run(() => CannotSeeCards() || IsTesting(builder)))
        {
            await Shown("Removing a scratch worktree…", () => RemoveScratchQuietly(builder));
        }
    }

    private bool IsTesting(string builder) => IsBeingChecked?.Invoke(builder, WorkstreamRole.Tester) == true;

    /// <summary>
    /// Closes the checks of a step whose work is over, when nothing will settle them, so the owner is not asked about them.
    /// In the background.
    /// </summary>
    public Task CloseIfFinished(string builder) => Background(builder, async () =>
    {
        CheckStepFacts? step = _stepOf(builder);

        if (step is not null && _records.Of(step.RecordsFolder).Read().IsUntold && !CannotBeTold(builder))
        {
            await ActOnFinishedPass(step);
        }

        if (_scratch.Exists(builder) && (step is null || !_records.Of(step.RecordsFolder).Read().IsUnderway))
        {
            await RemoveScratch(builder);
        }

        bool isUnsettled = step is not null && _records.Of(step.RecordsFolder).Read() is { HasAny: true, IsConverged: false, ClosedBecause: null };

        if (isUnsettled && await _window.Run(CannotSeeCards))
        {
            return;
        }

        bool hasNewCount = LookForCommits(builder, step);

        if (!isUnsettled || FinishedOf?.Invoke(step!) is not { } finished)
        {
            if (hasNewCount)
            {
                await ReadBoardAgain();
            }

            if (_finished.TryRemove(builder, out _))
            {
                await ReadBoardAgain();
            }

            return;
        }

        bool isNews = _finished.TryAdd(builder, true);
        bool closed = await _window.Run(() => !CannotSeeCards() && new StepCheckEnd(_cards, _records.Of)
            .CloseIfIdle(step!, finished, role => IsBeingChecked?.Invoke(builder, role) == true, CannotBeTold(builder)));

        if (closed || isNews)
        {
            await ReadBoardAgain();
        }

        if (closed)
        {
            _failedTells.TryRemove(builder, out _);
            _log.Did(builder, $"closed before they settled, since {finished.Why}");
            await RemoveScratch(builder);
        }
    }, removeScratchOnFailure: false);

    private bool LookForCommits(string builder, CheckStepFacts? step)
    {
        int? before = CommitsSinceLastPass(builder);
        int? now = step is not null && _records.Of(step.RecordsFolder).Read() is { HasGivenUp: true } history
            ? CommitsSinceOf?.Invoke(builder, history.Passes[^1].Commit)
            : null;

        if (now is { } count)
        {
            _commitsSince[builder] = count;
        }
        else
        {
            _commitsSince.TryRemove(builder, out _);
        }

        return now != before;
    }

    private Task ReadBoardAgain() => _window.Run(() =>
    {
        _refreshes.Request();

        return true;
    });

    /// <summary>Closes the checks of each step given whose work is over, one at a time; does nothing while an earlier look runs.</summary>
    public async Task CloseFinished(IReadOnlyList<string> builders)
    {
        ArgumentNullException.ThrowIfNull(builders);

        if (Interlocked.Exchange(ref _isLooking, 1) == 1)
        {
            return;
        }

        try
        {
            foreach (string builder in builders)
            {
                await CloseIfFinished(builder).ConfigureAwait(false);
            }
        }
        finally
        {
            Interlocked.Exchange(ref _isLooking, 0);
        }
    }

    /// <summary>
    /// Removes, in the background, every scratch worktree whose step has no pass under way, and every one in
    /// <paramref name="retired"/>, a folder no session is given any more.
    /// </summary>
    public Task RemoveEndedScratch(IScratchWorktrees retired) => Work.Run(LookingAtChecks, async () =>
    {
        try
        {
            await Shown("Removing scratch worktrees no longer needed…", () =>
            {
                retired.RemoveAllBut(_ => false);
                _scratch.RemoveAllBut(builder => _stepOf(builder) is { } step && _records.Of(step.RecordsFolder).Read().IsUnderway);
            });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _log.Failed("scratch worktrees", exception);
        }
    });

    private Task Shown(string what, Action work) => Shown(what, () =>
    {
        work();

        return Task.CompletedTask;
    });

    private async Task Shown(string what, Func<Task> work)
    {
        IDisposable? busy = await _window.Run(() => Busy?.Invoke(what));

        try
        {
            await work();
        }
        finally
        {
            _ = _window.Run(() =>
            {
                busy?.Dispose();

                return true;
            });
        }
    }

    private async Task<bool> IsTestingStill(string builder)
    {
        if (!await _window.Run(() => IsTesting(builder)))
        {
            return false;
        }

        bool isTesting = true;
        await Shown("Waiting for the last pass's tests to close…", async () =>
        {
            Stopwatch waited = Stopwatch.StartNew();

            while (isTesting && waited.Elapsed < ClosingPatience)
            {
                await Task.Delay(TimeSpan.FromSeconds(1));
                isTesting = await _window.Run(() => IsTesting(builder));
            }
        });

        return isTesting;
    }

    // A comparison that fails is said in the review, never passed over.
    private async Task<TestComparison?> ComparedTests(CheckStepFacts step, Func<CheckStepFacts, TestComparison> changesOf)
    {
        TestComparison? compared = null;
        await Shown($"Comparing the tests of {step.Title} with what they were…", () =>
        {
            try
            {
                compared = changesOf(step);
            }
            catch (Exception exception)
            {
                _log.Failed(step.Builder, exception);
                compared = new TestComparison(exception.Message);
            }
        });

        return compared;
    }

    private async Task<string?> MakeScratch(CheckStepFacts step, string code)
    {
        if (await IsTestingStill(step.Builder))
        {
            return StillClosing;
        }

        string? why = null;
        await Shown($"Making the scratch worktree for {step.Title}'s tests…", () =>
        {
            try
            {
                why = _scratch.Make(step.Builder, code);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                why = exception.Message;
            }
        });

        return why;
    }

    // A session's tool call returns at once and nobody awaits this task, so whatever fails here is logged, or it is lost. A
    // step's work takes turns, so a pass is never closed, and its scratch worktree never removed, while another one starts.
    private async Task<string?> HoldoutStillWaitedFor(string builder)
    {
        Stopwatch waited = Stopwatch.StartNew();
        string? why;

        while ((why = HoldoutWaitOf?.Invoke(builder)) is not null && waited.Elapsed < HoldoutPatience)
        {
            await Task.Delay(HoldoutLook);
        }

        return why;
    }

    private Task Background(string builder, Func<Task> work, bool removeScratchOnFailure) => Work.Run(LookingAtChecks, async () =>
    {
        SemaphoreSlim turn = _turns.GetOrAdd(builder, _ => new SemaphoreSlim(1, 1));
        await turn.WaitAsync();

        try
        {
            await work();
        }
        catch (Exception exception)
        {
            _log.Failed(builder, exception);

            if (removeScratchOnFailure)
            {
                await RemoveScratch(builder);
            }
        }
        finally
        {
            turn.Release();
        }
    });

    private void RemoveScratchQuietly(string builder)
    {
        try
        {
            _scratch.Remove(builder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _log.Failed(builder, exception);
        }
    }
}
