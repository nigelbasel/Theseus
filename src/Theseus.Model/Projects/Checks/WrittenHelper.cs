namespace Theseus.Model.Projects;

/// <summary>Code in a test file that tests share, by its name.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Stops">The places where it, or what it calls in its file, leaves out the test that runs it.</param>
/// <param name="IsReached">Whether a test in its own file runs it, so that what it leaves out is known of that test.</param>
public sealed record WrittenHelper(string Name, IReadOnlyList<string> Stops, bool IsReached);
