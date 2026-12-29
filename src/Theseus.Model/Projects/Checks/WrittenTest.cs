namespace Theseus.Model.Projects;

/// <summary>One test as its file has it.</summary>
/// <param name="Name">Its name, with its class or its describe blocks.</param>
/// <param name="Assertions">What it asserts, in order; the rows of data it runs on are among them, since each is a test of its own.</param>
/// <param name="IsSkipped">Whether it never runs.</param>
/// <param name="Body">Its code without its layout, by which a renamed test is known.</param>
public sealed record WrittenTest(string Name, IReadOnlyList<TestAssertion> Assertions, bool IsSkipped, string Body)
{
    /// <summary>What of its own does not always run, when it is not skipped whole: a row of data by its key, or a place where it may leave itself out.</summary>
    public IReadOnlyList<string> SkippedParts { get; init; } = [];

    /// <summary>The places, other than its own, where code it shares with other tests may leave it out.</summary>
    public IReadOnlyList<string> SharedStops { get; init; } = [];

    /// <summary>Its own name, without its class or its describe blocks.</summary>
    public string OwnName => Name[(Name.LastIndexOfAny(['.', '>']) + 1)..].Trim();

    /// <summary>Whether something of this no longer always runs that did in the test it was.</summary>
    /// <param name="was">The test it was.</param>
    /// <param name="movedStops">The places that leave tests out which were moved out of shared code, and so were there already.</param>
    public bool IsNewlySkipped(WrittenTest was, IReadOnlySet<string> movedStops)
    {
        ArgumentNullException.ThrowIfNull(was);

        return !was.IsSkipped
               && (IsSkipped || SkippedParts.Concat(SharedStops).Count(part => !movedStops.Contains(part)) > was.SkippedParts.Count + was.SharedStops.Count
                   || SkippedParts.Except(was.SkippedParts).Any(part => was.Assertions.Any(assertion => assertion.Key == part)));
    }

    /// <summary>Whether this is another test moved or renamed: the same code, or the same name and everything the other asserted.</summary>
    public bool IsMovedFrom(WrittenTest other)
    {
        ArgumentNullException.ThrowIfNull(other);

        List<string> asserted = [.. Assertions.Select(assertion => assertion.Key)];

        return other.Assertions.All(assertion => asserted.Remove(assertion.Key))
               && (OwnName == other.OwnName || Body == other.Body);
    }
}
