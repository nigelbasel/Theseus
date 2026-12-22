namespace Theseus.Model.Projects;

/// <summary>One way a step's change checks less than the tests did before it.</summary>
/// <param name="Test">The test, with its class or its describe blocks.</param>
/// <param name="What">What was done to it, in words, with the assertion it concerns.</param>
/// <param name="Path">The test's file.</param>
public sealed record TestWeakening(string Test, string What, string Path)
{
    /// <summary>The weakening as the reviewer and the builder read it, which is also how a later pass knows it again.</summary>
    public string Text => $"{Path}, {Test}: {What}";
}
