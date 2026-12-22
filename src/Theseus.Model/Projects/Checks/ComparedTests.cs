namespace Theseus.Model.Projects;

/// <summary>What Theseus found when it compared a step's test files for one pass, which stands unless the reviewer accepts the builder's note on it.</summary>
/// <param name="Weakened">Each way the tests check less, as a finding of the pass.</param>
/// <param name="ChangedExpectations">Assertions that expect something else, for the reviewer to judge.</param>
/// <param name="NotCompared">What was not compared, each with why.</param>
/// <param name="Restored">The ids of earlier findings of this kind that no longer stand.</param>
public sealed record ComparedTests(IReadOnlyList<CheckFinding> Weakened, IReadOnlyList<string> ChangedExpectations,
    IReadOnlyList<string> NotCompared, IReadOnlyList<string> Restored)
{
    /// <summary>The reviewer's half with what Theseus found in it: every weakening but those whose note the reviewer accepted.</summary>
    /// <param name="review">The reviewer's half.</param>
    /// <param name="before">The passes before this one.</param>
    public ReviewHalf Into(ReviewHalf review, CheckHistory before)
    {
        ArgumentNullException.ThrowIfNull(review);
        ArgumentNullException.ThrowIfNull(before);

        HashSet<string> accepted = [.. review.AcceptedTestNotes.Select(note => note.Weakening)];
        IEnumerable<string> settled = before.Open.Where(finding => finding.Kind == FindingKind.TestWeakened && accepted.Contains(finding.Text))
            .Select(finding => finding.Id);

        return review with
        {
            Findings = [.. review.Findings, .. Weakened.Where(finding => !accepted.Contains(finding.Text))],
            Fixed = [.. review.Fixed.Except(StillStanding(accepted, before)).Concat(Restored).Concat(settled).Distinct()],
            Comments = string.Join(Environment.NewLine, Lines(review).Append(review.Comments)),
        };
    }

    private IEnumerable<string> StillStanding(HashSet<string> accepted, CheckHistory before)
    {
        HashSet<string> standing = [.. Weakened.Select(finding => finding.Text).Where(text => !accepted.Contains(text))];

        return before.Open.Where(finding => finding.Kind == FindingKind.TestWeakened && standing.Contains(finding.Text)).Select(finding => finding.Id);
    }

    private IEnumerable<string> Lines(ReviewHalf review) =>
    [
        .. NotCompared.Select(what => $"Theseus did not check whether tests were weakened in {what}."),
        .. review.AcceptedTestNotes.Select(note => $"Accepted, since the test expected the wrong thing: {note.Weakening}. {note.Why}"),
    ];
}
