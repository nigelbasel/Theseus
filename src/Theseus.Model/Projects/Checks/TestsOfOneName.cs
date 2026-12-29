namespace Theseus.Model.Projects;

/// <summary>The tests of one name in a file, before a change and after it, each matched with its own.</summary>
public sealed class TestsOfOneName(IReadOnlyList<WrittenTest> before, IReadOnlyList<WrittenTest> after)
{
    /// <summary>Whether one of them no longer always runs that did.</summary>
    /// <param name="movedStops">The places that leave tests out which were moved out of shared code.</param>
    public bool AreNewlySkipped(IReadOnlySet<string> movedStops) => Pairs().Any(pair => pair.Now.IsNewlySkipped(pair.Was, movedStops));

    private List<(WrittenTest Was, WrittenTest Now)> Pairs()
    {
        List<WrittenTest> left = [.. after];
        List<WrittenTest> changed = [];
        List<(WrittenTest Was, WrittenTest Now)> pairs = [];

        foreach (WrittenTest was in before)
        {
            if (left.Where(now => now.Body == was.Body).MaxBy(now => now.IsSkipped == was.IsSkipped) is { } same)
            {
                left.RemoveAt(left.FindIndex(now => ReferenceEquals(now, same)));
                pairs.Add((was, same));
            }
            else
            {
                changed.Add(was);
            }
        }

        return [.. pairs, .. changed.Zip(left)];
    }
}
