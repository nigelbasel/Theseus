using System.Globalization;

namespace Theseus.Model.Projects;

/// <summary>A project's rounds of requirements and its decisions, as its plan records them.</summary>
internal sealed class PlanRecords(Project project)
{
    public ProjectDecision<RoundRecord> Round(RoundRecord round)
    {
        ArgumentNullException.ThrowIfNull(round);

        if (round.Objectives.Count == 0)
        {
            return new ProjectDecision<RoundRecord>(new ProjectRefusal(ProjectRefusalKind.NoObjectivesNamed));
        }

        if (round.Objectives.FirstOrDefault(named => project.ObjectiveNumbered(named) is null) is { } missing)
        {
            return new ProjectDecision<RoundRecord>(new ProjectRefusal(ProjectRefusalKind.NoSuchObjective) { Objective = missing });
        }

        string name = project.Cell(round.Name, "a round's name");
        string why = project.Cell(round.Why, "why the requirements changed");
        string by = project.Cell(round.By, "who changed them");

        if (project.State.Sections.OfType<Rounds>().FirstOrDefault() is not { } rounds)
        {
            PlanRound first = new(1, "Round 1", project.FirstDecision ?? project.State.EarliestDate ?? round.Began, "The first requirements", by);
            List<PlanSection> sections = [.. project.State.Sections];
            rounds = new Rounds([first]);
            sections.Insert(RoundsPlace(sections), rounds);
            project.State = project.State with { Sections = sections };
        }

        int number = rounds.All.Count + 1;
        project.Replace(rounds, rounds with { All = [.. rounds.All, new PlanRound(number, name, round.Began, why, by)] });

        foreach (string objective in round.Objectives)
        {
            project.Change(objective, each => each with { Round = number });
        }

        project.Record(ProjectChangeKind.RoundBegan, name);

        return new ProjectDecision<RoundRecord>(round with { Number = number });
    }

    public void Decision(DateOnly date, string decision, string by)
    {
        Decision added = new(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), project.Cell(decision, "a decision"), project.Cell(by, "who decided"));

        if (project.State.Sections.OfType<Decisions>().FirstOrDefault() is { } decisions)
        {
            project.Replace(decisions, decisions with { All = [.. decisions.All, added] });
        }
        else
        {
            project.State = project.State with { Sections = [.. project.State.Sections, new Decisions([added])] };
        }

        project.Record(ProjectChangeKind.DecisionRecorded, added.Text);
    }

    private static int RoundsPlace(List<PlanSection> sections)
    {
        int criteria = sections.FindIndex(section => section is Note { Heading: "Acceptance criteria" });
        int phase = sections.FindIndex(section => section is Phase);

        return criteria >= 0 ? criteria + 1 : phase < 0 ? sections.Count : phase;
    }
}
