using System.Globalization;

namespace Theseus.Tests.Performance;

/// <summary>
/// How hard a soak run pushes: forty sessions calling tools every 3 s, a lock queue of twenty, a board refreshing every
/// 5 s, and a headless run started every 15 s whose child never reads its stdin, is slow to start
/// (THESEUS_SOAK_SLOW_START_S, 5 s), or behaves. THESEUS_SOAK_MINUTES sets how long it counts, THESEUS_SOAK_SESSIONS how
/// many sessions call, THESEUS_SOAK_PATIENCE_MS how long a tool waits on the board (-1 for as long as it takes), and
/// THESEUS_SOAK_LOAD=<c>reference</c> tops the machine up to the recorded working day, with free memory taken down to
/// THESEUS_SOAK_MEMORY_FLOOR_GB (12). The machine load is off otherwise, since it slows every other session too.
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
    TimeSpan SlowStart)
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
        TimeSpan.FromSeconds(Number("THESEUS_SOAK_SLOW_START_S", 5)));

    private static double Number(string name, double fallback) =>
        double.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
            ? value
            : fallback;
}
