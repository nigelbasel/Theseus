using System.Globalization;
using System.Text;
using Theseus.Model.Links;

namespace Theseus.Model.Projects;

/// <summary>
/// What the owner decides a report on: the criteria it claims in the plan's words, what it says was not done, what was decided
/// without them, and the review and test figures. A part the report lacks says so.
/// </summary>
/// <param name="report">The report's text.</param>
/// <param name="criteria">The criteria it may name, as they read when it was filed, or as the plan has them.</param>
/// <param name="figures">Review and test figures from Theseus's own records, shown each on a line as it was recorded.</param>
public sealed class ReportSummary(string report, IReadOnlyList<ReportedCriterion> criteria, IReadOnlyList<string> figures)
{
    /// <summary>The heading a report lists its own decisions under.</summary>
    public const string DecisionsHeading = "Decided without the owner";

    private readonly ReportSections _sections = new(report);

    /// <summary>The summary, as Markdown.</summary>
    public string Text
    {
        get
        {
            StringBuilder text = new();
            Part(text, "Criteria claimed", Claimed());
            Part(text, "Not done, skipped or worked around", Said(_sections.NotDone, "The report does not say what was not done."));
            Part(text, "Decided without you", Said(_sections.Under(DecisionsHeading), "The report does not say what was decided without you."));
            Part(text, "Review and tests", figures.Count == 0
                ? "Theseus has no review or test figures for this work."
                : string.Join('\n', figures.Select(figure => $"- {AsRecorded(figure)}")));

            return text.ToString();
        }
    }

    private string Claimed()
    {
        IReadOnlyList<DeliveredCriterion> named = new DeliveredCriteria(report).Criteria;

        return named.Count == 0
            ? "The report names no criteria."
            : string.Join('\n', named.Select(each => $"- {each}: {TextOf(each)}"));
    }

    private string TextOf(DeliveredCriterion named) =>
        criteria.FirstOrDefault(each => each.Objective == named.Objective && each.Place == named.Place)?.Text ?? "the plan has no such criterion";

    private static string Said(string? section, string absent) => string.IsNullOrWhiteSpace(section) ? absent : section;

    // A figure carries commands and test names as they were run, so nothing in it may be read as Markdown or end its line.
    private static string AsRecorded(string figure) => string.Concat(string.Join(' ', figure.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        .Select(at => MarkdownMarks.Contains(at, StringComparison.Ordinal) ? $"\\{at}" : at.ToString()))
        // A web address would be read as a link, inside which a backslash is shown, so its colon is escaped too.
        .Replace("://", "\\://", StringComparison.Ordinal);

    private const string MarkdownMarks = "\\`*_[]<>#|~";

    private static void Part(StringBuilder text, string heading, string what) =>
        text.Append(CultureInfo.InvariantCulture, $"## {heading}\n\n{what}\n\n");
}
