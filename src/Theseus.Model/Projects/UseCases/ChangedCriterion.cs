namespace Theseus.Model.Projects.UseCases;

/// <summary>A criterion a report names whose number no longer means what it did when the report was filed.</summary>
/// <param name="Named">The number the report gives.</param>
/// <param name="Was">How it read when the report was filed, or null when the report did not name it then.</param>
/// <param name="Now">The number that wording has in the plan now, or null when no criterion reads so.</param>
public sealed record ChangedCriterion(DeliveredCriterion Named, string? Was, DeliveredCriterion? Now)
{
    /// <inheritdoc />
    public override string ToString() => (Was, Now) switch
    {
        (null, _) => $"{Named} was not named when the report was filed",
        (_, null) => $"{Named} (\"{Was}\") was reworded or removed",
        _ => $"{Named} (\"{Was}\") is now {Now}",
    };
}
