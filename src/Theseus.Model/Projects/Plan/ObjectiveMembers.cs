using Theseus.Model.Domain;
using Theseus.Model.Settings;

namespace Theseus.Model.Projects;

/// <summary>The cards that work on a project's objectives, and their duties.</summary>
internal sealed class ObjectiveMembers(Project project)
{
    public void Add(string objective, ProjectWorkstreamRow row)
    {
        ArgumentNullException.ThrowIfNull(row);

        if (project.Objectives.SelectMany(each => each.Members).FirstOrDefault(each => Same(each.Slug, row.Slug)) is { } taken)
        {
            throw new ProjectEditRefusedException($"the slug {row.Slug} is already in {project.Name}, for {taken.Card}");
        }

        if (!ProjectMembership.IsSlug(row.Slug))
        {
            throw new ProjectEditRefusedException($"slug '{row.Slug}' is not lower-case letters, digits and hyphens");
        }

        project.Required(objective);
        Member added = new(project.NewId("m"), project.Cell(row.Workstream, "a card"), row.Slug, project.Cell(row.Branch, "a branch"),
            project.Cell(row.Repos, "the repos"))
        {
            What = string.IsNullOrWhiteSpace(row.What) ? null : project.Cell(row.What, "what it does"),
        };
        project.Change(objective, each => each with { Members = [.. each.Members, added] });
        project.Record(ProjectChangeKind.MemberAdded, added.Card);
    }

    public void Remove(string card)
    {
        if (Take([card]).Count == 0)
        {
            throw new ProjectEditRefusedException($"{card} is not in {project.Name}");
        }
    }

    public IReadOnlyList<ClearedRow> Take(IReadOnlyCollection<string> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);

        List<ClearedRow> taken = [];

        foreach (Objective objective in project.Objectives)
        {
            string? above = null;

            foreach (Member member in objective.Members)
            {
                if (cards.Contains(member.Card, StringComparer.OrdinalIgnoreCase))
                {
                    taken.Add(new ClearedRow(member.Card, objective.Number, member.Slug,
                        $"| {member.Card} | {member.Slug} | {member.Branch} | {member.Repos} | {member.What} |", above));
                }

                above = member.Slug;
            }

            project.Change(objective.Number, each => each with
            {
                Members = [.. each.Members.Where(member => !cards.Contains(member.Card, StringComparer.OrdinalIgnoreCase))],
            });
        }

        foreach (string card in taken.Select(row => row.Card).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            project.Record(ProjectChangeKind.MemberRemoved, card);
        }

        return taken;
    }

    public void PutBack(IReadOnlyList<ClearedRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        foreach (ClearedRow row in rows)
        {
            project.Required(row.Objective);

            if (project.Objectives.Any(each => each.Members.Any(member => Same(member.Slug, row.Slug))))
            {
                continue;
            }

            string[] cells = [.. row.Text.Split('|').Select(cell => cell.Trim())];
            Member back = new(project.NewId("m"), row.Card, row.Slug, cells[3], cells[4])
            {
                What = cells.ElementAtOrDefault(5) is { Length: > 0 } what ? what : null,
            };
            project.Change(row.Objective, each =>
            {
                List<Member> members = [.. each.Members];
                int above = members.FindIndex(member => Same(member.Slug, row.After));
                members.Insert(row.After is null ? 0 : above < 0 ? members.Count : above + 1, back);

                return each with { Members = members };
            });
            project.Record(ProjectChangeKind.MemberAdded, back.Card);
        }
    }

    public bool SetDuties(IReadOnlyDictionary<string, IReadOnlyList<string>> byObjective)
    {
        ArgumentNullException.ThrowIfNull(byObjective);

        bool changed = false;

        foreach (Objective objective in project.Objectives)
        {
            IReadOnlyList<string> duties = byObjective.GetValueOrDefault(objective.Number) ?? [];

            if (!duties.SequenceEqual(objective.Duties, StringComparer.Ordinal))
            {
                project.Change(objective.Number, each => each with { Duties = duties });
                changed = true;
            }
        }

        return changed;
    }

    private static bool Same(string? one, string? other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);
}
