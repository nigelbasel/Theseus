namespace Theseus.Model.Links;

/// <summary>The owner's words where there is room for one line: their first line, with … when there is more.</summary>
public sealed record OwnersWords(string Words)
{
    /// <summary>The one line.</summary>
    public string InOneLine
    {
        get
        {
            string[] lines = Words.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            return lines.Length > 1 ? $"{lines[0]} …" : lines.FirstOrDefault() ?? string.Empty;
        }
    }
}
