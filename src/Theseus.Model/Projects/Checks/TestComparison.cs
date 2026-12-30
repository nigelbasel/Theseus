namespace Theseus.Model.Projects;

/// <summary>How a step's change left the tests that were there before it.</summary>
/// <param name="Weakenings">Assertions deleted or loosened, tests deleted, and tests newly skipped.</param>
/// <param name="ChangedExpectations">Assertions that expect something else, and are as strict as they were.</param>
/// <param name="NotCompared">What could not be compared, each with why; empty when everything was.</param>
public sealed record TestComparison(IReadOnlyList<TestWeakening> Weakenings, IReadOnlyList<string> ChangedExpectations,
    IReadOnlyList<string> NotCompared)
{
    /// <summary>A comparison that could not be made, with why.</summary>
    public TestComparison(string notMadeBecause) : this([], [], []) => NotMadeBecause = notMadeBecause;

    /// <summary>Why nothing at all was compared, or null when the change was.</summary>
    public string? NotMadeBecause { get; }

    /// <summary>The commits the tests were compared from: where the branch leaves the primary, then those of earlier passes.</summary>
    public IReadOnlyList<string> From { get; init; } = [];

    /// <summary>What is weakened when compared from an earlier pass's commit, by which that pass's findings still stand.</summary>
    public IReadOnlyList<TestWeakening> StillWeakened { get; init; } = [];

    /// <summary>The step's commit the tests were compared at.</summary>
    public string To { get; init; } = string.Empty;

    /// <summary>What is weakened since an earlier pass's base, when the step's work has landed since, or may have: its own, or other work that landed with it.</summary>
    public IReadOnlyList<TestWeakening> Landed { get; init; } = [];

    /// <summary>The comparison as a pass has it: what a reviewer accepted before is not raised again, and when none could be made, what stood still stands.</summary>
    public ComparedTests In(int pass, CheckHistory before)
    {
        ArgumentNullException.ThrowIfNull(before);

        List<CheckFinding> open = [.. before.Open.Where(finding => finding.Kind == FindingKind.TestWeakened)];
        HashSet<string> accepted = [.. before.Passes.SelectMany(each => each.Review.AcceptedTestNotes).Select(note => note.Weakening)];
        List<TestWeakening> openOnes = [.. open.Select(finding => finding.Weakening).OfType<TestWeakening>()];
        IEnumerable<TestWeakening> found = NotMadeBecause is null
            ? Weakenings.Concat(StillWeakened.Where(still => openOnes.Any(still.IsOfTheSameTestAs)))
            : openOnes;
        List<TestWeakening> standing = [.. found.Where(weakening => !accepted.Contains(weakening.Text)).DistinctBy(weakening => weakening.Text)];

        return new ComparedTests([.. standing.Select((weakening, index) => new CheckFinding($"{pass}.T{index + 1}", FindingKind.TestWeakened, weakening.Text) { Weakening = weakening })],
            ChangedExpectations,
            NotMadeBecause is { } why ? [$"the whole change: {why}"] : NotCompared,
            [.. open.Where(finding => standing.All(weakening => weakening.Text != finding.Text)).Select(finding => finding.Id)])
        {
            IsCarriedOver = NotMadeBecause is not null,
            From = From,
            To = To,
            Landed = [.. Landed.Select(weakening => weakening.Text).Except(accepted).Except(standing.Select(weakening => weakening.Text))],
        };
    }
}
