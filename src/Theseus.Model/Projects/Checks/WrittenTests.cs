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

    /// <summary>The code its tests share, by name.</summary>
    public IReadOnlyList<WrittenHelper> Helpers { get; init; } = [];

    /// <summary>The places where the code its tests share may leave out a test in another file, by the name such a test runs that code by.</summary>
    public ILookup<string, string> StopsElsewhere { get; init; } = Array.Empty<string>().ToLookup(stop => stop);

    /// <summary>Every place where a test in it, or one that runs its shared code, may be left out.</summary>
    public IEnumerable<string> Stops => Tests.SelectMany(test => test.SkippedParts.Concat(test.SharedStops)).Concat(Helpers.SelectMany(helper => helper.Stops));

    /// <summary>The compiler conditions in it, the code they leave out, which was not read, and what is under them.</summary>
    public string Conditional { get; init; } = string.Empty;
}
