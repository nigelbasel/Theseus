namespace Theseus.Model.Locks;

/// <summary>
/// When a test run may start: only while free memory stays above <see cref="FloorGb"/> once the run has taken its size.
/// A run's size is its label's entry in <see cref="SuitesGb"/>, matched from the start of the label so a sequence's steps
/// share it, or <see cref="DefaultSuiteGb"/>.
/// </summary>
/// <param name="FloorGb">The free memory kept for everything else on the machine.</param>
/// <param name="DefaultSuiteGb">What a run is expected to take when its label has no size of its own.</param>
/// <param name="SuitesGb">Sizes by suite label, set from the peaks the runs recorded.</param>
public sealed record MemoryRule(double FloorGb = 12, double DefaultSuiteGb = 4, IReadOnlyDictionary<string, double>? SuitesGb = null)
{
    public static MemoryRule Default { get; } = new();

    public long FloorBytes => Bytes(FloorGb);

    public long SizeOf(string purpose)
    {
        ArgumentNullException.ThrowIfNull(purpose);

        KeyValuePair<string, double>? match = (SuitesGb ?? new Dictionary<string, double>())
            .Where(entry => purpose.StartsWith(entry.Key, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(entry => entry.Key.Length)
            .Select(entry => (KeyValuePair<string, double>?)entry)
            .FirstOrDefault();

        return Bytes(match?.Value ?? DefaultSuiteGb);
    }

    private static long Bytes(double gigabytes) => (long)Math.Round(gigabytes * MemorySize.Gigabyte);

}
