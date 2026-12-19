using Theseus.Model.Links;

namespace Theseus.Model.Projects.UseCases;

/// <summary>
/// The user accepted a report: the criteria its <c>Delivers:</c> line names are ticked with the
/// report as their evidence, and its objective's heading is marked Done once every one of its criteria is ticked.
/// </summary>
public sealed class AcceptReport
{
    private readonly Action<string, Action<Project>> _write;
    private readonly TickDeliveredCriteria _ticks;

    /// <summary>Creates the use case.</summary>
    /// <param name="write">
    /// Applies an edit to a project's file, by name, and returns the text written, throwing
    /// <see cref="ProjectEditRefusedException"/> when it is refused.
    /// </param>
    /// <param name="events">Where criterion ticks are kept; null keeps none.</param>
    public AcceptReport(Action<string, Action<Project>> write, PieceEvents? events = null)
    {
        _write = write;
        _ticks = new TickDeliveredCriteria(write, events);
    }

    /// <summary>Ticks what the report delivered and marks its objective Done if nothing is left unticked; what it did.</summary>
    /// <param name="project">The project's name.</param>
    /// <param name="objective">The objective's number.</param>
    /// <param name="report">Where the report is.</param>
    /// <param name="text">The report's text.</param>
    /// <param name="acceptedOn">The day the user accepted it.</param>
    /// <param name="reported">The criteria as they read when it was filed, or null when that was not kept.</param>
    public AcceptedReportOutcome Accepted(string project, string objective, string report, string text, DateOnly acceptedOn,
        IReadOnlyList<ReportedCriterion>? reported = null)
    {
        ArgumentNullException.ThrowIfNull(objective);

        DeliveredTicks ticks = _ticks.Accepted(project, report, text, acceptedOn, reported);
        int open = 0;
        bool done = false;
        _write(project, current =>
        {
            Objective found = current.Objectives.FirstOrDefault(each => each.Number == objective)
                              ?? throw new ProjectEditRefusedException($"there is no objective {objective}");
            open = found.Criteria.Count(criterion => !criterion.IsMet);
            done = found.IsDone;
        });

        return new AcceptedReportOutcome(ticks, open, done);
    }
}
