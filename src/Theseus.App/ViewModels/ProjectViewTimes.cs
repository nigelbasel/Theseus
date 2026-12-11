using Theseus.Model.Reporting.Time;

namespace Theseus.App.ViewModels;

/// <summary>Puts the recorded time on a project view's boxes, headings and summary.</summary>
internal sealed class ProjectViewTimes(ProjectViewModel view)
{
    public void Show(TimeTotals totals)
    {
        foreach (PieceNodeViewModel node in view.AllNodes)
        {
            node.Time = node.Piece.IsListed ? totals.ForPiece(view.Name, node.Name) : totals.ForCard(node.Piece.CardKey);
        }

        foreach (PhaseHeadingViewModel phase in view.Phases)
        {
            foreach (ObjectiveHeadingViewModel objective in phase.Objectives)
            {
                objective.Time = Sum(objective.Pieces.Select(piece => piece.Time));
            }

            phase.Time = Sum(phase.Objectives.Select(objective => objective.Time));
        }

        view.Time = totals.ForProject(view.Name);
        view.TimeOnNoPiece = totals.NotOnAnyOf(view.Name,
            view.Phases.SelectMany(phase => phase.Objectives).SelectMany(objective => objective.Pieces).Select(piece => piece.Name));
    }

    private static TimeSpent Sum(IEnumerable<TimeSpent> parts) => parts.Aggregate(TimeSpent.None, (sum, part) => sum.Plus(part));
}
