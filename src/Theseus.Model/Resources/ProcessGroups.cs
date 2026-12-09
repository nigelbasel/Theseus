namespace Theseus.Model.Resources;

/// <summary>
/// The kinds of process that load the machine while the factory runs, by executable name: Claude Code sessions, builds
/// and test hosts, the virtual machine Docker's containers run in, browsers, node, Microsoft Defender and Theseus itself.
/// A process of no kind is left out.
/// </summary>
public sealed class ProcessGroups
{
    private static readonly IReadOnlyList<(string Name, Func<string, bool> Holds)> Kinds =
    [
        ("Claude sessions", name => Is(name, "claude")),
        ("builds and tests", name => Is(name, "dotnet", "VBCSCompiler", "MSBuild", "csc") || Starts(name, "testhost")),
        ("WSL and Docker", name => Starts(name, "vmmem", "com.docker", "docker") || Is(name, "wslservice", "wslhost", "wsl")),
        ("browsers", name => Is(name, "msedge", "chrome", "firefox", "msedgewebview2")),
        ("node", name => Is(name, "node")),
        ("Defender", ResourceSampler.Defender.Contains),
        ("Theseus", name => Starts(name, "Theseus")),
    ];

    /// <summary>Each kind with at least one process running, the busiest first.</summary>
    public IReadOnlyList<ProcessGroupLoad> Of(IEnumerable<(ProcessCounters Process, double Cpu, double Io)> processes)
    {
        ArgumentNullException.ThrowIfNull(processes);

        return processes
            .Select(each => (each.Process, each.Cpu, each.Io, Kind: KindOf(each.Process.Name)))
            .Where(each => each.Kind is not null)
            .GroupBy(each => each.Kind!, StringComparer.Ordinal)
            .Select(group => new ProcessGroupLoad(group.Key, group.Count(), group.Sum(each => each.Cpu),
                group.Sum(each => each.Process.PrivateBytes), group.Sum(each => each.Io)))
            .OrderByDescending(group => group.CpuPercent)
            .ThenByDescending(group => group.PrivateBytes)
            .ToList();
    }

    private static string? KindOf(string name) => Kinds.FirstOrDefault(kind => kind.Holds(name)).Name;

    private static bool Is(string name, params string[] names) => names.Contains(name, StringComparer.OrdinalIgnoreCase);

    private static bool Starts(string name, params string[] prefixes) =>
        prefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
}
