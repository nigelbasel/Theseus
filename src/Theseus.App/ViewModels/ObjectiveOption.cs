using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

public sealed record ObjectiveOption(string Number, string Title, PlanState? State = null)
{
    public string Text => $"{Number} {Title}";

    public string Line => $"{Text}{State?.Suffix}";

    public bool IsDone => State == PlanState.Done;

    public int Rank => State == PlanState.UnderWay ? 0 : State == PlanState.Next ? 1 : IsDone ? 3 : 2;
}
