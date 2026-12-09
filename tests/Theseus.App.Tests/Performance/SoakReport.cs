using System.Globalization;
using System.Text;
using Theseus.Model.Mcp;

namespace Theseus.Tests.Performance;

/// <summary>
/// A soak run's report, in Markdown: what it ran, each measure against its budget, what held the window, the
/// collection pauses, the slowest of everything with when it ended, and the warm-up apart.
/// </summary>
internal sealed class SoakReport(SoakProfile profile, SoakLatencies latencies)
{
    private TimeSpan _pausedBefore;
    private int _fullBefore;
    private IReadOnlyList<(string Name, double Milliseconds)> _warming = [];

    /// <summary>Ends the warm-up: what it measured is set apart, and collections are counted from here.</summary>
    public void WarmedUp()
    {
        _warming = latencies.Restart();
        _pausedBefore = GC.GetTotalPauseDuration();
        _fullBefore = GC.CollectionCount(2);
    }

    /// <summary>The report as it stands.</summary>
    public string Text(TimeSpan warmUp, long heldBytes)
    {
        StringBuilder text = new();
        text.AppendLine(CultureInfo.InvariantCulture,
                $"Soak: {profile.Duration.TotalMinutes:0} min, {profile.Sessions} sessions every {profile.CallEvery.TotalSeconds:0} s, "
                + $"{profile.LockPollers} lock pollers, board refresh every {profile.RefreshEvery.TotalSeconds:0} s, "
                + $"machine load {(profile.MachineLoad ? $"{LoadGenerator.Targets}, free memory to the floor ({heldBytes / (1024 * 1024 * 1024)} GB held at the end)" : "off")}, "
                + $"tool patience {(profile.Patience == Timeout.InfiniteTimeSpan ? "none" : $"{(profile.Patience ?? BoardPatience.Default).TotalMilliseconds:0} ms")}")
            .AppendLine()
            .AppendLine("| Measure | Count | p50 ms | p95 ms | max ms | Over budget |")
            .AppendLine("|---|---|---|---|---|---|");

        foreach ((string name, IReadOnlyList<double> milliseconds) in latencies.All())
        {
            List<double> sorted = [.. milliseconds.Order()];
            string over = SoakBudgets.For(name) is { } budget
                ? sorted.Count(each => each > budget.TotalMilliseconds).ToString(CultureInfo.InvariantCulture)
                : string.Empty;
            text.AppendLine(CultureInfo.InvariantCulture,
                $"| {name} | {sorted.Count} | {At(sorted, 0.5):0} | {At(sorted, 0.95):0} | {sorted[^1]:0} | {over} |");
        }

        text.AppendLine()
            .AppendLine(CultureInfo.InvariantCulture,
                $"Garbage collection: {(GC.GetTotalPauseDuration() - _pausedBefore).TotalMilliseconds:0} ms paused in all, "
                + $"{GC.CollectionCount(2) - _fullBefore} full collections.")
            .AppendLine()
            .AppendLine("The slowest, with the time each ended:")
            .AppendLine()
            .AppendLine("| Ended | Measure | ms |")
            .AppendLine("|---|---|---|");

        foreach ((DateTime at, string name, double milliseconds) in latencies.Outliers().Take(25))
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"| {at:HH:mm:ss.fff} | {name} | {milliseconds:0} |");
        }

        return text.AppendLine()
            .Append(CultureInfo.InvariantCulture, $"Not counted: the first {warmUp.TotalSeconds:0} s, as a cold process starts every session at once. Its slowest: ")
            .AppendJoin(", ", _warming.Select(each => string.Create(CultureInfo.InvariantCulture, $"{each.Name} {each.Milliseconds:0} ms")))
            .AppendLine(".")
            .ToString();
    }

    private static double At(List<double> sorted, double share) => sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * share))];
}
