using Theseus.Model.Links;

namespace Theseus.Model.Projects.UseCases;

/// <summary>
/// When the owner accepts a report, ticks the criteria its <c>Delivers:</c> line names, each with the report as its
/// evidence. Only what the report names is ticked: a criterion is never ticked by a check nobody ran, a criterion already
/// ticked keeps its own evidence, and a number project.md does not have, or whose criterion reads otherwise than when the
/// report was filed, is reported, not guessed at.
/// </summary>
public sealed class TickDeliveredCriteria
{
    private readonly Action<string, Action<Project>> _write;
    private readonly PieceEvents? _events;

    /// <summary>Creates the use case.</summary>
    /// <param name="write">
    /// Applies an edit to a project's file, by name, and returns the text written, throwing
    /// <see cref="ProjectEditRefusedException"/> when it is refused: the board's own edit path.
    /// </param>
    /// <param name="events">Where criterion ticks are kept, with their time and who made them; null keeps none.</param>
    public TickDeliveredCriteria(Action<string, Action<Project>> write, PieceEvents? events = null)
    {
        _write = write;
        _events = events;
    }

    /// <summary>Ticks what an accepted report delivered.</summary>
    /// <param name="project">The project's name.</param>
    /// <param name="report">Where the report is, as its evidence names it.</param>
    /// <param name="text">The report's text.</param>
    /// <param name="acceptedOn">The day the owner accepted it.</param>
    /// <param name="reported">The criteria as they read when it was filed; null when that was not kept, and they go by number alone.</param>
    public DeliveredTicks Accepted(string project, string report, string text, DateOnly acceptedOn,
        IReadOnlyList<ReportedCriterion>? reported = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(text);

        IReadOnlyList<DeliveredCriterion> named = new DeliveredCriteria(text).Criteria;
        List<DeliveredCriterion> ticked = [];
        List<DeliveredCriterion> already = [];
        List<DeliveredCriterion> notFound = [];
        List<ChangedCriterion> changed = [];

        if (named.Count == 0)
        {
            return new DeliveredTicks(ticked, already, notFound, changed);
        }

        string evidence = $"{report}, accepted {acceptedOn:yyyy-MM-dd}";
        _write(project, current =>
        {
            ticked.Clear();
            already.Clear();
            notFound.Clear();
            changed.Clear();
            CriteriaAsReported asReported = new(reported, new PlanCriteria(current).All);

            foreach (DeliveredCriterion criterion in named)
            {
                Criterion? At(DeliveredCriterion place) => current.Objectives.FirstOrDefault(objective => objective.Number == place.Objective)?
                    .Criteria.ElementAtOrDefault(place.Place - 1);

                if (asReported.ChangeOf(criterion) is { } change)
                {
                    if (change is { IsInItsObjective: true, Now: { } moved } && At(moved)?.IsMet == true)
                    {
                        already.Add(criterion);
                    }
                    else
                    {
                        changed.Add(change);
                    }

                    continue;
                }

                Criterion? found = At(criterion);

                if (found is null)
                {
                    notFound.Add(criterion);

                    continue;
                }

                if (found.IsMet)
                {
                    already.Add(criterion);

                    continue;
                }

                current.TickCriterion(criterion.Objective, criterion.Place - 1, found.Text, true, evidence).OrRefuse();
                ticked.Add(criterion);
            }
        });

        foreach (DeliveredCriterion criterion in ticked)
        {
            _events?.Criterion(project, criterion.Objective, criterion.Place - 1, true, null);
        }

        return new DeliveredTicks(ticked, already, notFound, changed);
    }
}
