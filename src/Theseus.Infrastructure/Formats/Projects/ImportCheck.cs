using System.Text.RegularExpressions;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Formats.Projects;

/// <summary>
/// Whether a project was brought in whole: written out and brought in again it is the same, and what is written out reads
/// as the original file did and has every one of its lines.
/// </summary>
/// <param name="original">The original file's text.</param>
public sealed partial class ImportCheck(string original, Project project)
{
    private static readonly string[] _rewritten = ["**Round:**", "| Workstream "];
    private static readonly string[] _header = ["**Kit:**", "**Primary branch:**", "**Before method-v0.2:**"];

    private readonly ProjectMarkdown _markdown = new(new ProjectStates());

    /// <summary>What was lost, or null when nothing was.</summary>
    public string? Problem
    {
        get
        {
            string written = _markdown.Render(project.State);
            ProjectFileReading again = ProjectFileReader.Read(project.Name, written);

            if (again.File is not { } file)
            {
                return $"what Theseus would write does not read: {again.Reason}";
            }

            if (ProjectFileReader.Read(project.Name, original).File is not { } source)
            {
                return "the original file does not read";
            }

            List<string> before = Facts(source);
            List<string> after = Facts(file);

            if (!before.SequenceEqual(after, StringComparer.Ordinal))
            {
                string lost = before.Except(after).Concat(after.Except(before)).FirstOrDefault() ?? "the order of its objectives";

                return $"not everything came across: {lost}";
            }

            if (LostLine(written) is { } line)
            {
                return $"a line did not come across: {line}";
            }

            return _markdown.Render(new ProjectMarkdownImport(project.Name, written).As(new ProjectId("check")).State) == written
                ? null
                : "it does not come out the same twice";
        }
    }

    // A line must be there as often as it was. Only its spacing, its letter case, a state word and a label it was joined under may differ.
    private string? LostLine(string written)
    {
        string[] before = [.. Lines(original)];
        string[] after = [.. Lines(written)];
        string kept = Bare(string.Join('\n', after));

        return _header.FirstOrDefault(label => before.Count(line => Starts(line, label)) > after.Count(line => Starts(line, label)))
               ?? before.Where(line => !_header.Concat(_rewritten).Any(label => Starts(line, label))
                                       && !line.All(letter => letter is '|' or '-' or ':' or ' '))
                   .GroupBy(line => Bare(line).TrimEnd('|'), StringComparer.OrdinalIgnoreCase)
                   .Where(group => Times(group.Key, kept) < group.Count())
                   .Select(group => group.First())
                   .FirstOrDefault();
    }

    private static IEnumerable<string> Lines(string text) => text.Split('\n').Select(line => line.Trim())
        .Select(line => line.StartsWith('#') ? StateWord().Replace(line, match => match.Groups["rest"].Success ? $" ({match.Groups["rest"].Value})" : string.Empty) : line);

    private static bool Starts(string line, string label) => line.StartsWith(label, StringComparison.Ordinal);

    private static int Times(string part, string whole)
    {
        int times = 0;

        for (int at = whole.IndexOf(part, StringComparison.OrdinalIgnoreCase); at >= 0 && part.Length > 0;
             at = whole.IndexOf(part, at + part.Length, StringComparison.OrdinalIgnoreCase))
        {
            times++;
        }

        return times;
    }

    private static string Bare(string text) => string.Concat(
        text.Replace(ProjectCriterion.EvidenceLabel, string.Empty, StringComparison.Ordinal).Where(letter => !char.IsWhiteSpace(letter)));

    private static List<string> Facts(ProjectFile file) =>
    [
        $"title {file.Title}, branch {file.PrimaryBranch}, kit {file.Kit}, before {string.Join(',', file.BeforeKit.Order(StringComparer.Ordinal))}",
        .. file.RoundsTable.Select(round => $"round {round.Number} {round.Name} {round.Began} {round.Why} {round.By}"),
        .. file.Phases.SelectMany(phase => (IEnumerable<string>)
        [
            $"phase {phase.Number} {phase.Name} {IsLater(phase.State)} gate {phase.ExitGate}",
            .. phase.Objectives.SelectMany(objective => (IEnumerable<string>)
            [
                $"objective {objective.Number} {objective.Title} {(phase.State == PlanState.Later ? string.Empty : IsLater(objective.State))} round {objective.Round} {string.Join(',', objective.Pipelines)}",
                .. objective.Criteria.Select(criterion => $"criterion of {objective.Number} {(criterion.IsTicked ? "met" : "open")} {criterion.Waiting?.Line}: {criterion.Text}"),
                .. objective.Workstreams.Select(row => $"card of {objective.Number} {row.Workstream} {row.Slug} {row.Branch} {row.Repos} {row.What}"),
            ]),
        ]),
    ];

    private static string IsLater(PlanState? state) => state == PlanState.Later ? "later" : string.Empty;

    [GeneratedRegex(@"\s*\((Done|Under way|Next|Later)(,\s*(?<rest>[^()]*))?\)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex StateWord();
}
