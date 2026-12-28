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

    /// <summary>The places in the code its tests share where a test may leave itself out, each by the class it is in, or empty in a script.</summary>
    public IReadOnlyList<string> SharedStops { get; init; } = [];

    /// <summary>The compiler conditions in it, the code they leave out, which was not read, and what is under them.</summary>
    public string Conditional { get; init; } = string.Empty;
}
