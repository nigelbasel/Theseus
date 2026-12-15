using System.Globalization;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Formats.Projects;

/// <summary>A project written out as Markdown, whole, for people who read it without Theseus.</summary>
/// <param name="states">What states its objectives and phases are in.</param>
public sealed class ProjectMarkdown(ProjectStates states)
{
    private const string Columns = "| Workstream | Slug | Branch | Repos |";

    /// <summary>The whole text.</summary>
    public string Render(ProjectState project)
    {
        ArgumentNullException.ThrowIfNull(project);

        List<string> blocks = [$"# {project.Title}", Header(project), project.Intro];

        foreach (PlanSection section in project.Sections)
        {
            blocks.AddRange(section switch
            {
                Phase phase => Blocks(phase),
                Note note => [$"## {note.Heading}", note.Text],
                Rounds rounds => ["## Rounds", Table(rounds), rounds.After],
                Decisions decisions => ["## Decisions", decisions.Before, Table(decisions), decisions.After],
                _ => throw new InvalidOperationException($"{section.GetType().Name} has no Markdown"),
            });
        }

        return string.Join("\n\n", blocks.Where(block => block.Length > 0)) + "\n";
    }

    private static string Header(ProjectState project) => Lines(
    [
        $"**Kit:** {project.Kit}",
        $"**Primary branch:** {project.PrimaryBranch}",
        .. project.BeforeKit.Count > 0 ? [$"**Before method-v0.2:** {string.Join(", ", project.BeforeKit)}"] : Array.Empty<string>(),
    ]);

    private IEnumerable<string> Blocks(Phase phase)
    {
        yield return string.Create(CultureInfo.InvariantCulture, $"## Phase {phase.Number}: {phase.Name}{states.Of(phase).Suffix}");
        yield return phase.Intro;
        yield return phase.ExitGate.Length > 0 ? $"**Exit gate:** {phase.ExitGate}" : string.Empty;

        foreach (string block in phase.Objectives.SelectMany(objective => Blocks(objective, phase)))
        {
            yield return block;
        }
    }

    private IEnumerable<string> Blocks(Objective objective, Phase phase)
    {
        string heading = $"### Objective {objective.Number}: {objective.Title}{states.Of(objective, phase).Suffix}";
        yield return objective.Round > 1 ? string.Create(CultureInfo.InvariantCulture, $"{heading}\n**Round:** {objective.Round}") : heading;
        yield return objective.Intro;

        List<string> criteria = [];

        foreach (Criterion criterion in objective.Criteria)
        {
            criteria.Add(Line(criterion));

            if (criterion.After.Length > 0)
            {
                yield return Lines(criteria);
                yield return criterion.After;
                criteria.Clear();
            }
        }

        yield return Lines(criteria);
        yield return Lines([$"**Pipeline:** {Pipeline(objective)}", .. Table(objective)]);
        yield return Lines(objective.Duties);
        yield return objective.Outro;
    }

    private static string Line(Criterion criterion) => Lines(
    [
        $"- [{(criterion.IsMet ? "x" : " ")}] {criterion.Text}",
        .. criterion.Waiting is { } waiting ? [$"      {CriterionWaiting.Label} {waiting}"] : Array.Empty<string>(),
        .. criterion.Evidence is { } evidence ? [$"      {ProjectCriterion.EvidenceLabel} {evidence}"] : Array.Empty<string>(),
    ]);

    private static string Pipeline(Objective objective) => objective.Pipelines.Count == 0
        ? "[to be chosen]"
        : string.Join(" or ", objective.Pipelines.Select(pipeline => pipeline.ToString().ToLowerInvariant()));

    private static IEnumerable<string> Table(Objective objective)
    {
        bool what = objective.Members.Any(member => member.What is not null);

        return
        [
            what ? $"{Columns} What |" : Columns,
            what ? "|---|---|---|---|---|" : "|---|---|---|---|",
            .. objective.Members.Select(member => $"| {member.Card} | {member.Slug} | {member.Branch} | {member.Repos} |{(what ? $" {member.What} |" : string.Empty)}"),
        ];
    }

    private static string Table(Rounds rounds) => Lines(
    [
        "| Round | Name | Began | Why | By |",
        "|---|---|---|---|---|",
        .. rounds.All.Select(round => string.Create(CultureInfo.InvariantCulture,
            $"| {round.Number} | {round.Name} | {round.Began:yyyy-MM-dd} | {round.Why} | {round.By} |")),
    ]);

    private static string Table(Decisions decisions) => Lines(
    [
        "| Date | Decision | By |",
        "|---|---|---|",
        .. decisions.All.Select(decision => decision.AsWritten ?? $"| {decision.Date} | {decision.Text} | {decision.By} |"),
    ]);

    private static string Lines(IEnumerable<string> lines) => string.Join('\n', lines);
}
