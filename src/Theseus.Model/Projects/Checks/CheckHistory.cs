using System.Globalization;

namespace Theseus.Model.Projects;

/// <summary>A coding step's passes of review and tests, as its <c>checks.jsonl</c> and the pass under way hold them.</summary>
/// <param name="Passes">The finished passes, in order.</param>
/// <param name="Current">The pass under way, or null.</param>
public sealed record CheckHistory(IReadOnlyList<CheckPass> Passes, PassInProgress? Current = null)
{
    /// <summary>How many passes run before an unconverged loop stops and asks.</summary>
    public const int PassLimit = 5;

    /// <summary>Whether any pass has run, is running or was closed.</summary>
    public bool HasAny => Passes.Count > 0 || Current is not null || ClosedBecause is not null;

    /// <summary>Whether a pass is under way.</summary>
    public bool IsUnderway => Current is not null;

    /// <summary>Why the pass under way could not start a card of it, so it waits to be started again; null when it is not stalled.</summary>
    public string? StalledBecause => Current?.Stalled;

    /// <summary>Whether the last pass found nothing to fix and nothing that counts against the step failed.</summary>
    public bool IsConverged => Passes.Count > 0 && Passes[^1].IsClean && Current is null && ClosedBecause is null;

    /// <summary>Whether the loop has run its five passes without converging, and the owner has not let it go on, so it stops and asks.</summary>
    public bool HasGivenUp => Passes.Count >= PassLimit && Passes.Count > LetRunOnAfter && !IsConverged && Current is null && ClosedBecause is null;

    /// <summary>How many finished passes there were when the project's lead was given these checks to decide on; 0 when it was not.</summary>
    public int HandedToLeadAfter { get; init; }

    /// <summary>Why the project's lead asks the owner to decide about these checks, in its words; null when it does not.</summary>
    public string? OwnerAskedBecause { get; init; }

    /// <summary>Whether checks that gave up wait on the project's lead, which has not asked the owner.</summary>
    public bool IsWithLead => HasGivenUp && HandedToLeadAfter == Passes.Count && OwnerAskedBecause is null;

    /// <summary>Why they were closed before they settled, since the step's work is over; null when they were not.</summary>
    public string? ClosedBecause { get; init; }

    /// <summary>Whether the last finished pass has not been acted on yet.</summary>
    public bool IsUntold { get; init; }

    /// <summary>The pass closed before both its halves were in, with any it had; null when none was closed.</summary>
    public PassInProgress? Unfinished { get; init; }

    /// <summary>What the owner is told when he is asked to accept a step whose checks were closed; null when they were not.</summary>
    public string? Unsettled => ClosedBecause is null
        ? null
        : $"Its review and tests were not settled. {(Sticking is { } sticking ? $"Last found: {sticking.TrimEnd('.')}." : Passes.Count == 0 ? "No pass of them finished." : "The last pass that finished found nothing to fix, but a later one did not finish.")}";

    /// <summary>How many finished passes the owner let it go on past: it gives up again only once a later pass has not settled.</summary>
    public int LetRunOnAfter { get; init; }

    /// <summary>The number the next pass takes.</summary>
    public int NextPass => (Current?.Pass ?? Passes.Count) + 1;

    /// <summary>Every finding of every pass, with the pass that raised it.</summary>
    public IReadOnlyList<(int Pass, CheckFinding Finding)> Findings =>
        [.. Passes.SelectMany(pass => pass.Review.Findings.Select(finding => (pass.Pass, finding)))];

    /// <summary>The findings not yet fixed.</summary>
    public IReadOnlyList<CheckFinding> Open => [.. Findings.Where(each => !IsFixed(each.Pass, each.Finding)).Select(each => each.Finding)];

    /// <summary>The commits between which the finished passes compared the tests.</summary>
    public EarlierComparisons Compared
    {
        get
        {
            HashSet<string> open = [.. Open.Where(finding => finding.Kind == FindingKind.TestWeakened).Select(finding => finding.Text)];

            return new EarlierComparisons(
                [.. Passes.Where(pass => pass.Review.Findings.Any(finding => open.Contains(finding.Text))).SelectMany(pass => pass.Review.ComparedFrom).Distinct()],
                [.. Passes.SelectMany(pass => pass.Review.ComparedFrom).Distinct()],
                [.. Passes.Select(pass => pass.Review.ComparedTo).Where(commit => commit.Length > 0).Distinct()]);
        }
    }

    /// <summary>
    /// Whether a finding is fixed: a later reviewer said so, or a later pass found nothing at all to fix in the whole change.
    /// </summary>
    public bool IsFixed(int pass, CheckFinding finding)
    {
        ArgumentNullException.ThrowIfNull(finding);

        return Passes.Where(later => later.Pass > pass)
            .Any(later => later.Review.Findings.Count == 0 || later.Review.Fixed.Contains(finding.Id, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    /// What was last found that is not settled: in a half of a pass closed before it finished, else by the last finished
    /// pass, its first finding, else its first failure; null when neither found anything.
    /// </summary>
    public string? Sticking =>
        Sticks(Unfinished?.Review, Unfinished?.Tests) ?? (Passes.Count > 0 && !Passes[^1].IsClean ? Sticks(Passes[^1].Review, Passes[^1].Tests) : null);

    private static string? Sticks(ReviewHalf? review, TestsHalf? tests) =>
        review?.Findings.Count > 0 ? review.Findings[0].Text
        : tests?.Scenarios.FirstOrDefault(scenario => !scenario.Passed) is { } scenario ? $"the hidden scenario {scenario.Name} fails: {scenario.Reason}"
        : tests is not { Failed: > 0 } ? null
        : string.IsNullOrWhiteSpace(tests.Failures) ? $"{Count(tests.Failed, "test")} still fail"
        : $"{Count(tests.Failed, "test")} still fail: {FirstLine(tests.Failures)}";

    /// <summary>
    /// Once its review has passed, each result of its last pass as Theseus recorded it beside what the Tests card reported;
    /// null before.
    /// </summary>
    public string? RecordedBesideReported => !IsConverged
        ? null
        : string.Join(" ", Passes[^1].Tests.Scenarios.Select(scenario => $"Hidden scenario {scenario.Name}: passed, {scenario.Source}.")
            .Prepend(Passes[^1].Tests.RecordedBesideReported));

    /// <summary>The line the step's card shows, such as "Review: 3 passes, 7 findings, all fixed · Tests: 4,612 run, 0 failed".</summary>
    public string Summary
    {
        get
        {
            if (!HasAny)
            {
                return "No review or tests yet.";
            }

            List<string> parts = [];

            if (Passes.Count > 0)
            {
                int findings = Findings.Count;
                int open = Open.Count;
                string fixedWords = findings == 0 ? string.Empty : open == 0 ? ", all fixed" : $", {open} open";
                TestsHalf tests = Passes[^1].Tests;
                parts.Add($"Review: {Count(Passes.Count, "pass")}, {Count(findings, "finding")}{fixedWords}");
                string onPrimary = tests.FailingOnBase.Count == 0 ? string.Empty : $", {Number(tests.FailingOnBase.Count)} failing on the primary too";
                parts.Add($"Tests: {Number(tests.Run)} run, {Number(tests.Failed)} failed{onPrimary}");
            }

            if (Current is { } current)
            {
                parts.Add($"pass {current.Pass} under way");
            }

            if (ClosedBecause is { } closed)
            {
                parts.Add($"closed, since {closed}");
            }

            return string.Join(" · ", parts);
        }
    }

    private static string Count(int count, string one) =>
        $"{Number(count)} {(count == 1 ? one : one.EndsWith('s') ? one + "es" : one + "s")}";

    private static string Number(int count) => count.ToString("N0", CultureInfo.InvariantCulture);

    private static string FirstLine(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries)[0].Trim();
}
