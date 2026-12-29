namespace Theseus.Model.Projects;

/// <summary>A piece of the code that tests share: a set-up, or a method they call.</summary>
/// <param name="Name">The name it is called by.</param>
/// <param name="Words">Every name its code mentions; one asked of another object, as in page.Open(), starts with a dot.</param>
/// <param name="Stops">The places where it leaves out the test that runs it, each by its code and the condition round it.</param>
public sealed record SharedPiece(string Name, IReadOnlySet<string> Words, IReadOnlyList<string> Stops)
{
    /// <summary>The name by which a test in another file runs it, such as the class whose set-up it is; null when none can.</summary>
    public string? RunElsewhereBy { get; init; } = Name;
}
