namespace Theseus.Model.Projects;

/// <summary>A kind of review finding, in the words the user reads.</summary>
public sealed class FindingKindName(FindingKind kind)
{
    /// <summary>"class size", "comment not needed".</summary>
    public string Words => kind switch
    {
        FindingKind.ClassSize => "class size",
        FindingKind.PartialClass => "partial class",
        FindingKind.ExtraComment => "comment not needed",
        FindingKind.CommentDrift => "comment disagrees with the code",
        FindingKind.Diagram => "diagram disagrees with the text or the code",
        FindingKind.CodingRule => "coding rule",
        _ => kind.ToString().ToLowerInvariant(),
    };
}
