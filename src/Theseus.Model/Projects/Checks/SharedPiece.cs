namespace Theseus.Model.Projects;

/// <summary>A piece of the code that tests share: a set-up, or a method they call.</summary>
/// <param name="Name">The name it is called by.</param>
/// <param name="Words">Every name its code mentions.</param>
/// <param name="Stops">The places where it leaves out the test that runs it, each by its code and the condition round it.</param>
public sealed record SharedPiece(string Name, IReadOnlySet<string> Words, IReadOnlyList<string> Stops);
