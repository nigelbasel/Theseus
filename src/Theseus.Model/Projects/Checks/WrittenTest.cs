namespace Theseus.Model.Projects;

/// <summary>One test as its file has it.</summary>
/// <param name="Name">Its name, with its class or its describe blocks.</param>
/// <param name="Assertions">What it asserts, in order; the rows of data it runs on are among them, since each is a test of its own.</param>
/// <param name="IsSkipped">Whether it never runs.</param>
/// <param name="Body">Its code without its layout, by which a renamed test is known.</param>
public sealed record WrittenTest(string Name, IReadOnlyList<TestAssertion> Assertions, bool IsSkipped, string Body)
{
    /// <summary>What of it does not always run, when it is not skipped whole: a row of data by its key, or a place where it may stop itself.</summary>
    public IReadOnlyList<string> SkippedParts { get; init; } = [];

    /// <summary>Tests of one name, taken as one.</summary>
    public WrittenTest(IReadOnlyList<WrittenTest> tests)
        : this(tests[0].Name, [.. tests.SelectMany(test => test.Assertions)], tests.All(test => test.IsSkipped), string.Concat(tests.Select(test => test.Body)))
    {
        SkippedParts = [.. tests.SelectMany(test => test.IsSkipped ? ["a test of this name"] : test.SkippedParts)];
    }

    /// <summary>Whether something of this no longer always runs that did in the test it was.</summary>
    public bool IsNewlySkipped(WrittenTest was)
    {
        ArgumentNullException.ThrowIfNull(was);

        return !was.IsSkipped
               && (IsSkipped || SkippedParts.Count > was.SkippedParts.Count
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

    private string OwnName => Name[(Name.LastIndexOfAny(['.', '>']) + 1)..].Trim();
}
