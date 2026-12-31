namespace Theseus.Model.Projects;

/// <summary>What a test runs of the code its file shares.</summary>
/// <param name="Stops">The places where that code may leave the test out.</param>
/// <param name="Names">Every name that the test and that code mention, some of which may be of code in another file.</param>
public sealed record SharedReach(IReadOnlyList<string> Stops, IReadOnlySet<string> Names);
