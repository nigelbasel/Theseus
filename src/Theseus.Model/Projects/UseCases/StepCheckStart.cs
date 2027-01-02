using System.Globalization;
using Theseus.Model.Domain;
using Theseus.Model.Links;

namespace Theseus.Model.Projects.UseCases;

/// <summary>
/// A coding step asked for checks: Theseus starts the next pass of review and tests itself, with the step's Review and
/// Tests cards made beneath it the first time. A pass already under way is not started twice; a half of it whose card has
/// stopped without reporting is started again. A pass whose card cannot be made or started is marked stalled, with why, and
/// waits for the owner to start it again.
/// </summary>
public sealed class StepCheckStart
{
    private readonly ICheckCards _cards;
    private readonly Func<string, StepCheckRecords> _records;
    private readonly string _codingRules;

    /// <summary>Creates the use case.</summary>
    /// <param name="cards">The board.</param>
    /// <param name="records">A step's check records, by its folder.</param>
    /// <param name="codingRules">The coding rules of the method in use, which every review is given.</param>
    public StepCheckStart(ICheckCards cards, Func<string, StepCheckRecords> records, string codingRules)
    {
        _cards = cards;
        _records = records;
        _codingRules = codingRules;
    }

    /// <summary>
    /// Starts the step's next pass, or the missing half of the one under way; what it did, in a line. When a card cannot be
    /// made or started the pass is marked stalled with why, and what failed is thrown on.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <param name="onlyIfNeverChecked">
    /// Whether to start only a step that has had no pass at all: its report arriving asks this, so a report sent after the
    /// checks converged starts nothing.
    /// </param>
    public string Run(CheckStepFacts step, bool onlyIfNeverChecked = false)
    {
        ArgumentNullException.ThrowIfNull(step);

        StepCheckRecords records = _records(step.RecordsFolder);
        CheckHistory history = records.Read();

        if (onlyIfNeverChecked && history.HasAny)
        {
            return $"{step.Title} has been checked already.";
        }

        if (history.IsUntold)
        {
            return $"Pass {history.Passes.Count} of {step.Title} has just come in, and its result is told first.";
        }

        bool resuming = history.IsUnderway;
        history = records.Begin();

        if (step.TestChanges is { } compared && history.Current is { Review: null })
        {
            history = records.Compared(compared);
        }

        PassInProgress pass = history.Current!;
        string testsBrief = new TestsBrief(step.Title, step.Slug, step.RecordsFolder, step.BaseBranch, ResultsFile(step, pass.Pass), pass.Pass)
        {
            CopyOf = step.Scratch.Length == 0 ? string.Empty : step.Worktree,
        }.Text;
        List<string> started = [];

        try
        {
            string reviewBrief = new ReviewBrief(step.Title, step.RecordsFolder, step.BaseBranch, pass.Pass, history.Open, _codingRules)
            {
                Spec = step.Spec,
                SpecFile = step.Spec.Text is { } spec ? records.KeepSpec(spec) : string.Empty,
                TestsFile = pass.ComparedTests is { } found && new ComparedTestsForReview(found, step.BaseBranch).Text is { Length: > 0 } tests
                    ? records.KeepComparedTests(tests) : string.Empty,
            }.Text;
            string reviewer = _cards.CardFor(step, WorkstreamRole.Reviewer, [], reviewBrief);
            string tester = _cards.CardFor(step, WorkstreamRole.Tester, step.HoldoutFolder.Length == 0 ? [] : [step.HoldoutFolder], testsBrief);

            List<string> refused = [];

            if (pass.Review is null && !(resuming && _cards.IsRunning(reviewer)))
            {
                Start(reviewer, reviewBrief, "review", started, refused);
            }

            if (pass.Tests is null && !(resuming && _cards.IsRunning(tester)))
            {
                if (step.NoScratchBecause is { } why)
                {
                    refused.Add($"its tests card was not started, since its scratch worktree could not be made: {why}");
                }
                else if (step.NoHoldoutBecause is { } notYet)
                {
                    refused.Add($"its tests card was not started: {notYet}");
                }
                else
                {
                    Start(tester, testsBrief, "tests", started, refused);
                }
            }

            if (refused.Count > 0)
            {
                throw new InvalidOperationException(string.Join("; ", refused));
            }
        }
        catch (Exception exception)
        {
            records.Stall(exception.Message);

            throw;
        }

        return started.Count == 0
            ? $"Pass {pass.Pass} of review and tests of {step.Title} is under way."
            : $"Started {string.Join(" and ", started)} of {step.Title}, pass {pass.Pass}.";
    }

    private void Start(string key, string brief, string half, List<string> started, List<string> refused)
    {
        if (_cards.Start(key, brief) is { } why)
        {
            refused.Add($"its {half} card could not be started: {why}");
        }
        else
        {
            started.Add(half);
        }
    }

    private static string ResultsFile(CheckStepFacts step, int pass) => step.HoldoutFolder.Length == 0
        ? string.Empty
        : Path.Combine(step.HoldoutFolder, VerifierCard.ResultsFolder,
            $"{step.Slug}-pass{pass}-{step.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}.md");
}
