namespace Theseus.Model.Projects;

/// <summary>One way a step's change checks less than the tests did before it.</summary>
/// <param name="Test">The test, with its class or its describe blocks.</param>
/// <param name="What">What was done to it, in words, with the assertion it concerns.</param>
/// <param name="Path">The test's file.</param>
public sealed record TestWeakening(string Test, string What, string Path)
{
    /// <summary>What was done to a test deleted whole.</summary>
    public const string Deleted = "the test was deleted";

    /// <summary>The assertion as it was before the change; null when it is the whole test that was deleted or skipped.</summary>
    public string? Assertion { get; init; }

    /// <summary>Whether this and another, found from the same commit, weaken the same thing, however the code reads since.</summary>
    public bool IsOfTheSameTestAs(TestWeakening other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return Path == other.Path && Test == other.Test && (Assertion is null || other.Assertion is null || Assertion == other.Assertion);
    }

    /// <summary>The weakening as the reviewer and the builder read it, by which its note is known.</summary>
    public string Text => $"{Path}, {Test}: {What}";
}
