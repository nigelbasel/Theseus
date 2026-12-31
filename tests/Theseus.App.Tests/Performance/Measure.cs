namespace Theseus.Tests.Performance;

/// <summary>One timed operation: what it is called in the budgets file, what to do untimed before each run, and the run.</summary>
internal sealed record Measure(string Name, Action Run)
{
    /// <summary>Done before each run and not timed, such as changing one card on disk before the board reads it.</summary>
    public Action? Before { get; init; }

    /// <summary>
    /// What a run is timed against, when the shared calibration's work in memory is not the same kind of work: under load,
    /// listing folders slows by more than serialising does, so a measure that mostly lists folders is timed against a listing.
    /// </summary>
    public Measure? Calibration { get; init; }
}
