using System.Globalization;

namespace Theseus.Tests.Performance;

/// <summary>
/// How hard a soak run pushes, sized from the reference load recorded on 2026-12-08: about 40 sessions calling tools, a
/// lock queue of 20, a board refreshing every few seconds, and a headless run started every 15 s whose child never reads
/// its stdin, or is slow to start (THESEUS_SOAK_SLOW_START_S, 5 s), or behaves. Window holds over 100 ms are always
/// reported, and fail the run only when THESEUS_SOAK_WINDOW_BUDGET is 1, until the window's own work is off its thread. The machine load (processors, memory, disk) is off unless
/// THESEUS_SOAK_LOAD is <c>reference</c>, since on a working machine it slows every other session too.
/// </summary>
internal sealed record SoakProfile(
    TimeSpan Duration,
    int Sessions,
    TimeSpan CallEvery,
    int LockPollers,
    TimeSpan PollEvery,
    TimeSpan HolderFor,
    TimeSpan RefreshEvery,
    bool MachineLoad,
    long MemoryFloorBytes,
    TimeSpan? Patience,
    TimeSpan HeadlessEvery,
    TimeSpan SlowStart,
    bool HoldsWithinBudget)
{
    /// <summary>The profile the environment asks for, or the reference's.</summary>
    public static SoakProfile FromEnvironment() => new(
        TimeSpan.FromMinutes(Number("THESEUS_SOAK_MINUTES", 2)),
        (int)Number("THESEUS_SOAK_SESSIONS", 40),
        TimeSpan.FromSeconds(3),
        20,
        TimeSpan.FromMilliseconds(500),
        TimeSpan.FromSeconds(10),
        TimeSpan.FromSeconds(5),
        string.Equals(Environment.GetEnvironmentVariable("THESEUS_SOAK_LOAD"), "reference", StringComparison.OrdinalIgnoreCase),
        (long)(Number("THESEUS_SOAK_MEMORY_FLOOR_GB", 12) * 1024 * 1024 * 1024),
        Number("THESEUS_SOAK_PATIENCE_MS", 0) switch
        {
            < 0 => Timeout.InfiniteTimeSpan,
            0 => null,
            double milliseconds => TimeSpan.FromMilliseconds(milliseconds),
        },
        TimeSpan.FromSeconds(15),
        TimeSpan.FromSeconds(Number("THESEUS_SOAK_SLOW_START_S", 5)),
        Number("THESEUS_SOAK_WINDOW_BUDGET", 0) > 0);

    private static double Number(string name, double fallback) =>
        double.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
            ? value
            : fallback;
}
