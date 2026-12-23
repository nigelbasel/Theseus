namespace Theseus.Model.Projects;

/// <summary>A test file as it is written.</summary>
/// <param name="Tests">Its tests, in order.</param>
/// <param name="Shared">What the code its tests share asserts.</param>
public sealed record WrittenTests(IReadOnlyList<WrittenTest> Tests, IReadOnlyList<TestAssertion> Shared)
{
    /// <summary>A file that could not be read.</summary>
    /// <param name="unreadBecause">Why.</param>
    public WrittenTests(string unreadBecause)
        : this([], [])
    {
        UnreadBecause = unreadBecause;
    }

    /// <summary>Why the file could not be read, or null when it was.</summary>
    public string? UnreadBecause { get; }

    /// <summary>The code a condition of the compiler leaves out, which was not read.</summary>
    public string LeftOut { get; init; } = string.Empty;
}
