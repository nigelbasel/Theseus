namespace Theseus.Model.Projects;

/// <summary>A test file as it is written.</summary>
/// <param name="Tests">Its tests, in order.</param>
/// <param name="Shared">What the code its tests share asserts.</param>
public sealed record WrittenTests(IReadOnlyList<WrittenTest> Tests, IReadOnlyList<TestAssertion> Shared);
