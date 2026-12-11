namespace Theseus.Model.Projects;

/// <summary>One decision.</summary>
/// <param name="Date">When it was made, as written.</param>
/// <param name="Text">What was decided.</param>
/// <param name="By">Who decided.</param>
public sealed record Decision(string Date, string Text, string By)
{
    /// <summary>The whole line of one written in a shape of the owner's own; null for the ordinary shape.</summary>
    public string? AsWritten { get; init; }
}
