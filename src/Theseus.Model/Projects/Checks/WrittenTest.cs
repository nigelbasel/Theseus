namespace Theseus.Model.Projects;

/// <summary>One test as its file has it.</summary>
/// <param name="Name">Its name, with its class or its describe blocks.</param>
/// <param name="Assertions">What it asserts, in order; the rows of data it runs on are among them, since each is a test of its own.</param>
/// <param name="IsSkipped">Whether it does not run.</param>
/// <param name="Body">Its code without its layout, by which a renamed test is known.</param>
public sealed record WrittenTest(string Name, IReadOnlyList<TestAssertion> Assertions, bool IsSkipped, string Body)
{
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
