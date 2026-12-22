using System.Text.RegularExpressions;

namespace Theseus.Model.Projects;

/// <summary>A report's sections, by their headings, whatever their level. A heading inside a code block is not one.</summary>
public sealed partial class ReportSections
{
    /// <summary>The heading every report back has, which says what was left out.</summary>
    public const string NotDoneHeading = "Not done, skipped or worked around";

    private const string EarlierNotDoneHeading = "Not done, and why";

    private readonly List<(string Heading, int Level, List<string> Lines)> _sections = [];

    /// <summary>Reads a report's text.</summary>
    public ReportSections(string report)
    {
        ArgumentNullException.ThrowIfNull(report);

        bool fenced = false;

        foreach (string line in report.ReplaceLineEndings("\n").Split('\n'))
        {
            bool isFence = line.TrimStart().StartsWith("```", StringComparison.Ordinal);
            fenced ^= isFence;

            if (!fenced && !isFence && Heading().Match(line) is { Success: true } heading)
            {
                _sections.Add((heading.Groups["text"].Value.Trim('*', '_', ':', ' '), heading.Groups["level"].Length, []));
            }
            else if (_sections.Count > 0)
            {
                _sections[^1].Lines.Add(line);
            }
        }
    }

    /// <summary>What was not done, skipped or worked around, in the report's words; empty when nothing is under its heading, null when it has none.</summary>
    public string? NotDone => Under(NotDoneHeading) ?? Under(EarlierNotDoneHeading);

    /// <summary>Why the report cannot be filed, naming what is missing, or null when it can.</summary>
    public string? WhyIncomplete => NotDone switch
    {
        null => $"The report was not filed: it has no \"{NotDoneHeading}\" section. Add that heading, and under it everything the brief or spec "
                + "asked for that you did not do, skipped or worked around, each with its reason, or \"Nothing\". Then report again.",
        "" => $"The report was not filed: nothing is written under its \"{NotDoneHeading}\" heading. Say what you did not do, skipped or worked "
              + "around, each with its reason, or write \"Nothing\". Then report again.",
        _ => null,
    };

    /// <summary>What is under a heading, with the headings below it, trimmed; null when the report has no such heading.</summary>
    public string? Under(string heading)
    {
        int at = _sections.FindIndex(section => string.Equals(section.Heading, heading, StringComparison.OrdinalIgnoreCase));

        if (at < 0)
        {
            return null;
        }

        IEnumerable<string> below = _sections.Skip(at + 1).TakeWhile(section => section.Level > _sections[at].Level)
            .SelectMany(section => section.Lines.Prepend($"{new string('#', section.Level)} {section.Heading}"));

        return Remark().Replace(string.Join('\n', _sections[at].Lines.Concat(below)), string.Empty).Trim();
    }

    [GeneratedRegex(@"^ {0,3}(?<level>#{1,6})\s+(?<text>.+?)\s*#*\s*$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Remark();
}
