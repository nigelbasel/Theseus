namespace Theseus.Model.Projects;

public sealed record Decision(string Date, string Text, string By)
{
    /// <summary>The whole line of one written in a shape of the owner's own; null for the ordinary shape.</summary>
    public string? AsWritten { get; init; }
}
