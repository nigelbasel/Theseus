namespace Theseus.Model.Projects;

/// <summary>
/// The tests gone from their files that are found again in another place. Every exact copy is matched before a test that has
/// gained something, so that one test never takes the copy of another.
/// </summary>
public sealed class MovedTests
{
    private readonly HashSet<WrittenTest> _moved = new(ReferenceEqualityComparer.Instance);

    /// <summary>Matches them.</summary>
    /// <param name="gone">The tests whose names are gone from their files.</param>
    /// <param name="added">The tests whose names are new in their files.</param>
    /// <param name="movedStops">The places that leave tests out which were moved out of shared code.</param>
    public MovedTests(IReadOnlyList<WrittenTest> gone, IReadOnlyList<WrittenTest> added, IReadOnlySet<string> movedStops)
    {
        ArgumentNullException.ThrowIfNull(gone);

        List<WrittenTest> left = [.. added];
        Match(gone, left, movedStops, (was, now) => now.Body == was.Body && now.Assertions.Count == was.Assertions.Count);
        Match(gone, left, movedStops, (_, _) => true);
    }

    /// <summary>Whether a test was moved.</summary>
    public bool Has(WrittenTest test) => _moved.Contains(test);

    private void Match(IReadOnlyList<WrittenTest> gone, List<WrittenTest> left, IReadOnlySet<string> movedStops, Func<WrittenTest, WrittenTest, bool> fits)
    {
        foreach (WrittenTest was in gone.Where(test => !_moved.Contains(test)))
        {
            // A test that ran and is skipped where it was moved to no longer runs; one skipped already lost nothing.
            WrittenTest? copy = left.Where(now => fits(was, now) && now.IsMovedFrom(was) && !now.IsNewlySkipped(was, movedStops))
                .OrderByDescending(now => now.OwnName == was.OwnName).ThenByDescending(now => now.IsSkipped == was.IsSkipped).ThenBy(now => now.Assertions.Count).FirstOrDefault();

            if (copy is not null)
            {
                left.RemoveAt(left.FindIndex(now => ReferenceEquals(now, copy)));
                _moved.Add(was);
            }
        }
    }
}
