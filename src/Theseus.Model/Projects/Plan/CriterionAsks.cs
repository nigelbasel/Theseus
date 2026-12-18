using Theseus.Model.Domain;

namespace Theseus.Model.Projects;

/// <summary>What a project's criteria wait on, and the questions they ask.</summary>
internal sealed class CriterionAsks(Project project)
{
    public ProjectDecision<WaitingChange> Set(string objective, int index, string shown, WaitingRequest ask)
    {
        ArgumentNullException.ThrowIfNull(ask);

        if (ask.Who is not { } who || !WaitingAsk.IsWritableWho(who) || (who == "work" && ask.What is null))
        {
            return new ProjectDecision<WaitingChange>(new ProjectRefusal(ProjectRefusalKind.NotAWho));
        }

        if (project.CriterionAsShown(objective, index, shown) is { } changed)
        {
            return new ProjectDecision<WaitingChange>(changed);
        }

        if (who != "none" && project.Required(objective).Criteria[index].IsMet)
        {
            return new ProjectDecision<WaitingChange>(new ProjectRefusal(ProjectRefusalKind.Ticked) { Objective = objective, Criterion = index + 1 });
        }

        if (!ask.IsOnAPerson)
        {
            return Waiting(new WaitingChange(objective, index, shown, who, ask.What));
        }

        if (!ask.IsAskable || ask.Question is not { } question)
        {
            return new ProjectDecision<WaitingChange>(new ProjectRefusal(ProjectRefusalKind.NotAQuestion));
        }

        return AnswerTo(question) is { } answer
            ? new ProjectDecision<WaitingChange>(new ProjectRefusal(ProjectRefusalKind.AlreadyAnswered) { Text = question, Answer = answer })
            : Waiting(new WaitingChange(objective, index, shown, who, WaitingAsk.Words(question, ask.Options, null)));
    }

    public void Hold(IEnumerable<WaitCriterion> criteria, int phase) =>
        Replace(criteria, criterion => (new WaitingAsk(criterion.IsOwnerAsk, criterion.Ask) { On = criterion.On }).Later(phase));

    public void Reassign(IEnumerable<WaitCriterion> criteria, string? who)
    {
        if (!string.IsNullOrWhiteSpace(who) && !WaitingAsk.IsWritableWho(who))
        {
            throw new ProjectEditRefusedException(
                $"\"{who}\" cannot be written as whom a criterion waits on: at most {WaitingAsk.LongestWho} characters, no colon or semicolon");
        }

        Replace(criteria, criterion => string.IsNullOrWhiteSpace(who)
            ? new WaitingAsk(true, criterion.Asked)
            : new WaitingAsk(false, criterion.Asked) { On = who.Trim() });
    }

    public void Replace(IEnumerable<WaitCriterion> criteria, Func<WaitCriterion, WaitingAsk?> replace)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        foreach (WaitCriterion criterion in criteria)
        {
            Criterion? found = project.Required(criterion.Objective).Criteria.ElementAtOrDefault(criterion.Index);
            List<WaitingAsk> asks = found?.Wait?.Asks.ToList() ?? [];
            int at = asks.FindIndex(criterion.Is);

            if (found is null || at < 0 || !string.Equals(found.Text, criterion.Text, StringComparison.Ordinal))
            {
                throw new ProjectEditRefusedException($"criterion {criterion.Index + 1} of objective {criterion.Objective} no longer waits on \"{criterion.Ask}\"");
            }

            asks.RemoveAt(at);

            if (replace(criterion) is { } replacement)
            {
                asks.Insert(at, replacement);
            }

            project.Change(criterion.Objective, each => each.With(criterion.Index, found with { Waiting = CriterionWaiting.Join(asks) }));
            project.Record(ProjectChangeKind.WaitingChanged, project.Place(criterion.Objective, criterion.Index));
        }
    }

    private ProjectDecision<WaitingChange> Waiting(WaitingChange change)
    {
        string? note = change.Note is { } said ? project.OneLine(said, "a note") : null;
        project.Change(change.Objective, each => each.With(change.Index, each.Criteria[change.Index] with { Waiting = note }));
        project.Record(ProjectChangeKind.WaitingChanged, project.Place(change.Objective, change.Index));

        return new ProjectDecision<WaitingChange>(change);
    }

    // The owner's answer to a question, from the decision the answer on the board records, or null when it has none.
    private string? AnswerTo(string question)
    {
        string answered = $"{Project.AnsweredPrefix}{question} → ";

        return project.Decisions.Select(decision => decision.AsWritten ?? decision.Text)
            .Select(text => text.IndexOf(answered, StringComparison.OrdinalIgnoreCase) is int at and >= 0 ? text[(at + answered.Length)..] : null)
            .OfType<string>().Select(rest => rest.Split('|')[0].Trim()).FirstOrDefault();
    }
}
