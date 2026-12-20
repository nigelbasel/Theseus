namespace Theseus.Model.Projects;

/// <summary>How one step went: its passes of review and tests, and each time the user sent it back.</summary>
/// <param name="Step">The step's title.</param>
/// <param name="Objective">Its objective's number, or null.</param>
/// <param name="Passes">Its finished passes, in order.</param>
/// <param name="SentBack">Each time it was sent back, oldest first.</param>
public sealed record StepMeasures(string Step, string? Objective, IReadOnlyList<CheckPass> Passes, IReadOnlyList<SentBack> SentBack)
{
    /// <summary>Its first pass with nothing to fix and nothing failing, or null.</summary>
    public CheckPass? CameRight => Passes.FirstOrDefault(pass => pass.IsClean);

    /// <summary>What its reviews found.</summary>
    public FindingCounts Findings => new(Passes.SelectMany(pass => pass.Review.Findings));
}
