namespace Theseus.Model.Projects;

/// <summary>
/// The places in code that tests share where a test may leave itself out, over every file of a change, so that a class moved
/// with its set-up gains none.
/// </summary>
public sealed class SharedStops(IReadOnlyList<WrittenTests> before, IReadOnlyList<WrittenTests> after)
{
    /// <summary>Whether tests that ran before may now be left out by code that this file shares.</summary>
    public bool AreGainedBy(WrittenTests was, WrittenTests now)
    {
        ArgumentNullException.ThrowIfNull(was);
        ArgumentNullException.ThrowIfNull(now);

        return now.SharedStops.Distinct().Any(group => In(now, group) > In(was, group) && IsMoreInAll(group) && ServesTestsThatWereThere(group, was, now));
    }

    private bool IsMoreInAll(string group) => group.Length == 0 || after.Sum(file => In(file, group)) > before.Sum(file => In(file, group));

    // A new class of new tests may leave itself out; a class of helpers that was there may serve any test.
    private bool ServesTestsThatWereThere(string group, WrittenTests was, WrittenTests now) => group.Length == 0
        ? was.Tests.Count > 0
        : before.Any(file => HasTestsIn(file, group)) || (!HasTestsIn(now, group) && was.Tests.Count + was.Shared.Count + was.SharedStops.Count > 0);

    private static int In(WrittenTests file, string group) => file.SharedStops.Count(stop => stop == group);

    private static bool HasTestsIn(WrittenTests file, string group) => file.Tests.Any(test => test.Name.StartsWith(group + ".", StringComparison.Ordinal));
}
