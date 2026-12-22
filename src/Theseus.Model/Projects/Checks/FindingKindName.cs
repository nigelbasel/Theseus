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
        FindingKind.TestWeakened => "test weakened",
        FindingKind.UnaskedRefactor => "refactor not asked for",
        FindingKind.DisabledTest => "test disabled",
        FindingKind.UnaskedFeature => "feature not asked for",
        FindingKind.DuplicatedCode => "duplicated code",
        _ => kind.ToString().ToLowerInvariant(),
    };
}
