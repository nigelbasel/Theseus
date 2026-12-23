namespace Theseus.Model.Projects;

/// <summary>What Theseus found when it compared a step's test files for one pass, which stands unless the reviewer accepts the builder's note on it.</summary>
/// <param name="Weakened">Each way the tests check less, as a finding of the pass.</param>
/// <param name="ChangedExpectations">Assertions that expect something else, for the reviewer to judge.</param>
/// <param name="NotCompared">What was not compared, each with why.</param>
/// <param name="Restored">The ids of earlier findings of this kind that no longer stand.</param>
public sealed record ComparedTests(IReadOnlyList<CheckFinding> Weakened, IReadOnlyList<string> ChangedExpectations,
    IReadOnlyList<string> NotCompared, IReadOnlyList<string> Restored)
{
    /// <summary>Whether the comparison could not be made, so what is weakened is what an earlier pass found.</summary>
    public bool IsCarriedOver { get; init; }

    /// <summary>The commits they were compared from.</summary>
    public IReadOnlyList<string> From { get; init; } = [];

    /// <summary>The step's commit they were compared at.</summary>
    public string To { get; init; } = string.Empty;

    /// <summary>What was weakened in work that landed, or may have, between two passes: the step's own, or other work that landed with it.</summary>
    public IReadOnlyList<string> Landed { get; init; } = [];

    /// <summary>The reviewer's half with what Theseus found in it: every weakening but those whose note the reviewer accepted, or saw put back once the work had landed.</summary>
    /// <param name="review">The reviewer's half.</param>
    /// <param name="before">The passes before this one.</param>
    public ReviewHalf Into(ReviewHalf review, CheckHistory before)
    {
        ArgumentNullException.ThrowIfNull(review);
        ArgumentNullException.ThrowIfNull(before);

        List<CheckFinding> putBack = [.. IsCarriedOver && review.IsRechecked ? Weakened.Where(finding => review.FixedSince.Any(each => IsOf(each, finding))) : []];
        HashSet<string> settledNow = [.. review.AcceptedTestNotes.Select(note => note.Weakening), .. putBack.Select(finding => finding.Text)];
        IEnumerable<string> settled = before.Open.Where(finding => finding.Kind == FindingKind.TestWeakened && settledNow.Contains(finding.Text))
            .Select(finding => finding.Id);

        return review with
        {
            Findings = [.. review.Findings, .. Weakened.Where(finding => !settledNow.Contains(finding.Text))],
            Fixed = [.. review.Fixed.Except(StillStanding(settledNow, before)).Concat(Restored).Concat(settled).Distinct()],
            FixedSince = [.. review.FixedSince.Select(each => putBack.FirstOrDefault(finding => IsOf(each, finding)) is { } finding ? each with { What = finding.Text } : each)],
            ComparedFrom = From,
            ComparedTo = To,
            Comments = string.Join(Environment.NewLine, Lines(review).Append(review.Comments)),
        };
    }

    private static bool IsOf(FixedSince each, CheckFinding finding) => each.What.Equals(finding.Id, StringComparison.OrdinalIgnoreCase) || each.What == finding.Text;

    private IEnumerable<string> StillStanding(HashSet<string> settled, CheckHistory before)
    {
        HashSet<string> standing = [.. Weakened.Select(finding => finding.Text).Where(text => !settled.Contains(text))];

        return before.Open.Where(finding => finding.Kind == FindingKind.TestWeakened && standing.Contains(finding.Text)).Select(finding => finding.Id);
    }

    private IEnumerable<string> Lines(ReviewHalf review) =>
    [
        .. NotCompared.Select(what => $"Theseus did not check whether tests were weakened in {what}."),
        .. Landed.Select(what => $"Weakened in work that landed since an earlier pass, by this step or by other work: {what}."),
        .. review.AcceptedTestNotes.Select(note => $"Accepted, since the test expected the wrong thing: {note.Weakening}. {note.Why}"),
    ];
}
