namespace Theseus.Model.Locks;

/// <summary>A run that could have been granted but for memory, with what the board says about it.</summary>
/// <param name="Who">Who asked.</param>
/// <param name="Purpose">The suite.</param>
/// <param name="Reading">Free and total memory when it was held back.</param>
/// <param name="FloorBytes">The free memory kept for everything else.</param>
/// <param name="SuiteBytes">What the run is expected to take.</param>
/// <param name="StartingBytes">What runs already granted are still expected to take.</param>
/// <param name="Biggest">The programs holding the most memory.</param>
public sealed record MemoryHold(
    string Who,
    string Purpose,
    MemoryReading Reading,
    long FloorBytes,
    long SuiteBytes,
    long StartingBytes,
    IReadOnlyList<MemoryConsumer> Biggest)
{
    public long NeededBytes => FloorBytes + SuiteBytes + StartingBytes;

    /// <summary>The reason as the waiter is told it.</summary>
    public string Reason =>
        $"held back for memory: {new MemorySize(Reading.FreeBytes)} free, and it starts only with {new MemorySize(NeededBytes)} " +
        $"({new MemorySize(FloorBytes)} kept free + {new MemorySize(SuiteBytes)} for this run" +
        (StartingBytes > 0 ? $" + {new MemorySize(StartingBytes)} for runs still starting)" : ")");

    /// <summary>The line the board shows.</summary>
    public string Text =>
        $"{Who} for {Purpose} is {Reason}." +
        (Biggest.Count == 0 ? string.Empty : $" Biggest: {string.Join(", ", Biggest.Select(consumer => $"{consumer.Name} {new MemorySize(consumer.Bytes)}"))}.");
}
