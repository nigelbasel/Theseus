using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Formats.Projects;

/// <summary>
/// Whether a project was brought in whole: written out and brought in again it is the same, and what is written out reads
/// as the original file did and has every one of its lines.
/// </summary>
/// <param name="original">The original file's text.</param>
/// <param name="project">The project brought in from it.</param>
public sealed class ImportCheck(string original, Project project)
{
    private static readonly string[] _rewritten = ["**Kit:**", "**Primary branch:**", "**Before method-v0.2:**", "**Round:**", "| Workstream "];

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

            List<string> before = Facts(ProjectFileReader.Read(project.Name, original).File!);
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

    // Headings and criteria are compared as facts; a label a line was joined under is no part of what it says.
    private string? LostLine(string written)
    {
        string kept = Bare(written);

        return original.Split('\n').Select(line => line.Trim())
            .FirstOrDefault(line => !line.StartsWith('#') && !_rewritten.Any(label => line.StartsWith(label, StringComparison.Ordinal))
                                    && !kept.Contains(Bare(line).TrimEnd('|'), StringComparison.OrdinalIgnoreCase)
                                    && !line.All(letter => letter is '|' or '-' or ':' or ' '));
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
}
