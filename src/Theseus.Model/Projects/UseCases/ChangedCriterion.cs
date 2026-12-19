namespace Theseus.Model.Projects.UseCases;

/// <summary>A criterion a report names whose number no longer means what it did when the report was filed.</summary>
/// <param name="Named">The number the report gives.</param>
/// <param name="Was">How it read when the report was filed, or null when the report did not name it then.</param>
/// <param name="Now">The number it has in the plan now, or null when that cannot be told.</param>
public sealed record ChangedCriterion(DeliveredCriterion Named, string? Was, DeliveredCriterion? Now)
{
    /// <summary>Whether <see cref="Now"/> is in the objective it was in, so it is the same criterion and not one worded alike.</summary>
    public bool IsInItsObjective { get; init; }

    /// <inheritdoc />
    public override string ToString() => (Was, Now) switch
    {
        (null, _) => $"{Named} was not among the criteria the report was filed with",
        (_, null) => $"{Named} (\"{Was}\") is not there any more as it was worded",
        _ => $"{Named} (\"{Was}\") is now {Now}",
    };
}
