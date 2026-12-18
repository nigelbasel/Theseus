using Theseus.Model.Projects;
using Theseus.Model.Projects.UseCases;

namespace Theseus.App.ViewModels;

/// <summary>
/// An objective's menu items that reshape the plan: move it, merge it into another or remove it when it is empty, and
/// move, merge or remove one of its criteria. Each asks where with a list to choose from, and makes the same use case the
/// tools make, so the change and its decision row are the same from the board as from a session.
/// </summary>
public sealed class PlanShapeMenu
{
    private readonly ProjectObjective _objective;
    private readonly ProjectFile _file;
    private readonly PlanShapeAsks _asks;
    private readonly Action<IPlanReshaping, string> _reshape;

    /// <summary>The items for one objective.</summary>
    /// <param name="objective">The objective, as the view shows it.</param>
    /// <param name="file">Its project's plan, as the view shows it.</param>
    /// <param name="asks">Asks the owner to choose from a list, or for a line of text.</param>
    /// <param name="reshape">Makes a change, saying the text given in the status bar when done.</param>
    public PlanShapeMenu(ProjectObjective objective, ProjectFile file, PlanShapeAsks asks, Action<IPlanReshaping, string> reshape)
    {
        _objective = objective ?? throw new ArgumentNullException(nameof(objective));
        _file = file ?? throw new ArgumentNullException(nameof(file));
        _asks = asks ?? throw new ArgumentNullException(nameof(asks));
        _reshape = reshape ?? throw new ArgumentNullException(nameof(reshape));
    }

    /// <summary>The menu items, those that do not apply to this objective left out.</summary>
    public IReadOnlyList<PieceActionViewModel> Items
    {
        get
        {
            bool hasNoCards = _objective.Workstreams.Count == 0;
            bool hasCriteria = _objective.Criteria.Count > 0;
            List<PieceActionViewModel> items =
            [
                new("Move objective…", AskMoveObjective, toolTip: "Move this objective to another phase or place; what follows is renumbered"),
            ];

            if (hasNoCards && Others.Count > 0)
            {
                items.Add(new PieceActionViewModel("Merge into objective…", AskMergeObjectives,
                    toolTip: "Give this objective's criteria to another and take it out of the plan"));
            }

            if (hasNoCards && !hasCriteria)
            {
                items.Add(new PieceActionViewModel("Remove objective…", AskRemoveObjective, toolTip: "Take this empty objective out of the plan"));
            }

            if (hasCriteria)
            {
                items.Add(new PieceActionViewModel("Move a criterion…", AskMoveCriterion, isEnabled: Others.Count > 0,
                    toolTip: "Move one of this objective's criteria to another objective, with its tick"));
                items.Add(new PieceActionViewModel("Merge a criterion…", AskMergeCriterion,
                    isEnabled: _file.Objectives.Sum(each => each.Criteria.Count) > 1,
                    toolTip: "Fold one of this objective's criteria into another that says the same"));
                items.Add(new PieceActionViewModel("Remove a criterion…", AskRemoveCriterion, toolTip: "Take one of this objective's criteria out"));
            }

            return items;
        }
    }

    private string Named => $"objective {_objective.Number}, {_objective.Title}";

    // The place it is in now, as MoveObjective names it: first, or after the objective before it.
    private (int Phase, string After) WhereItIs
    {
        get
        {
            ProjectPhase phase = _file.Phases.First(each => each.Objectives.Any(one => one.Number == _objective.Number));
            int at = phase.Objectives.ToList().FindIndex(each => each.Number == _objective.Number);

            return (phase.Number, at == 0 ? MoveObjective.First : phase.Objectives[at - 1].Number);
        }
    }

    private List<ProjectObjective> Others => [.. _file.Objectives.Where(each => each.Number != _objective.Number)];

    private void AskMoveObjective()
    {
        List<(string Label, int Phase, string After)> places = [.. _file.Phases.SelectMany(phase =>
            new[] { ($"Phase {phase.Number}, {phase.Name}: first", phase.Number, MoveObjective.First) }
                .Concat(phase.Objectives.Where(each => each.Number != _objective.Number)
                    .Select(each => ($"Phase {phase.Number}, {phase.Name}: after {each.Number} {each.Title}", phase.Number, each.Number))))];
        (int Phase, string After) here = WhereItIs;
        places.RemoveAll(place => place.Phase == here.Phase && place.After == here.After);

        if (_asks.Choose("Move objective", $"Where {Named} goes", [.. places.Select(place => place.Label)]) is { } chosen)
        {
            (_, int phase, string after) = places[chosen];
            _reshape(new MoveObjective(_objective.Number, _objective.Title, phase, after), $"Moved {Named}.");
        }
    }

    private void AskMergeObjectives()
    {
        if (ChooseObjective("Merge into objective", $"Which objective {Named} goes into") is { } into)
        {
            _reshape(new MergeObjectives(_objective.Number, _objective.Title, into.Number, into.Title), $"Merged {Named} into {into.Title}.");
        }
    }

    private void AskRemoveObjective()
    {
        if (_asks.AskText("Remove objective", $"Why {Named} goes (it is recorded as a decision)", string.Empty) is { } why)
        {
            _reshape(new RemoveObjective(_objective.Number, _objective.Title, why), $"Removed {Named}.");
        }
    }

    private void AskMoveCriterion()
    {
        if (ChooseCriterion("Move a criterion", "Which criterion moves") is { } index
            && ChooseObjective("Move a criterion", $"Which objective \"{_objective.Criteria[index].Text}\" goes to") is { } into)
        {
            _reshape(new MoveCriterion(_objective.Number, index, _objective.Criteria[index].Text, into.Number),
                $"Moved a criterion of {Named} to {into.Title}.");
        }
    }

    private void AskMergeCriterion()
    {
        if (ChooseCriterion("Merge a criterion", "Which criterion goes") is not { } index)
        {
            return;
        }

        string text = _objective.Criteria[index].Text;
        List<(ProjectObjective Objective, int Index, string Text)> kept = [.. _file.Objectives.SelectMany(objective =>
            objective.Criteria.Select((criterion, at) => (objective, at, criterion.Text)))
            .Where(each => !(each.objective.Number == _objective.Number && each.at == index))];

        if (_asks.Choose("Merge a criterion", $"Which criterion \"{text}\" is folded into",
                [.. kept.Select(each => $"{each.Objective.Number} {each.Objective.Title}: {each.Text}")]) is { } chosen)
        {
            (ProjectObjective into, int intoIndex, string intoText) = kept[chosen];
            _reshape(new MergeCriterion(_objective.Number, index, text, into.Number, intoIndex, intoText),
                $"Merged a criterion of {Named} into one of {into.Title}.");
        }
    }

    private void AskRemoveCriterion()
    {
        if (ChooseCriterion("Remove a criterion", "Which criterion goes") is { } index
            && _asks.AskText("Remove a criterion", "Why it goes (it is recorded as a decision)", string.Empty) is { } why)
        {
            _reshape(new RemoveCriterion(_objective.Number, index, _objective.Criteria[index].Text, why), $"Removed a criterion of {Named}.");
        }
    }

    private int? ChooseCriterion(string title, string prompt) =>
        _asks.Choose(title, $"{prompt}, of {Named}", [.. _objective.Criteria.Select((criterion, at) => $"{at + 1}. {criterion.Text}")]);

    private ProjectObjective? ChooseObjective(string title, string prompt) =>
        _asks.Choose(title, prompt, [.. Others.Select(each => $"{each.Number} {each.Title}")]) is { } chosen ? Others[chosen] : null;
}
