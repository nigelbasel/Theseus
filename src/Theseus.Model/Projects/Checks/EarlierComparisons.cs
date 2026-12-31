namespace Theseus.Model.Projects;

/// <summary>The commits between which a step's earlier passes compared its tests.</summary>
/// <param name="OpenFrom">Those compared from in the passes that found a weakened test still open.</param>
/// <param name="From">Those compared from in every pass.</param>
/// <param name="To">The step's commit each pass looked at, whether or not it could compare it.</param>
public sealed record EarlierComparisons(IReadOnlyList<string> OpenFrom, IReadOnlyList<string> From, IReadOnlyList<string> To)
{
    /// <summary>What a step's first pass has.</summary>
    public static readonly EarlierComparisons None = new([], [], []);
}
