namespace Theseus.Model.Projects;

/// <summary>What the owner says about a passage of a document they are deciding.</summary>
/// <param name="Passage">The passage, as it was drawn.</param>
/// <param name="Heading">The heading it was under, or empty when it was under none.</param>
/// <param name="Text">What they say about it.</param>
public sealed record PassageNote(string Passage, string Heading, string Text)
{
    /// <summary>The note under the passage it is about, as its writer reads it.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string Quoted
    {
        get
        {
            string quote = string.Join(Environment.NewLine, Passage.ReplaceLineEndings("\n").Split('\n').Select(line => $"> {line}"));

            return string.IsNullOrWhiteSpace(Text) ? quote : $"{quote}{Environment.NewLine}{Environment.NewLine}{Text}";
        }
    }
}
