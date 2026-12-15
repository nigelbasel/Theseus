using System.Diagnostics;
using Theseus.Model.Sessions;

namespace Theseus.Infrastructure.Platform.Edge;

/// <summary>
/// Removes the folders earlier runs of Edge left behind, which Windows or Edge held when the run tried to remove them.
/// A folder a running Edge names on its command line is in use, and is left.
/// </summary>
public sealed class EdgeLeftovers
{
    private readonly Func<IReadOnlyList<string>> _running;

    /// <summary>Creates the sweep.</summary>
    /// <param name="running">The command lines of the Edge processes running just now.</param>
    public EdgeLeftovers(Func<IReadOnlyList<string>> running) => _running = running ?? throw new ArgumentNullException(nameof(running));

    /// <summary>The sweep over the Edge processes running on this machine.</summary>
    public static EdgeLeftovers OnThisMachine { get; } = new EdgeLeftovers(RunningEdges);

    /// <summary>Removes every folder in the given one that no running Edge names; what is still held stays for the next sweep.</summary>
    public void Sweep(string folder)
    {
        string[] earlierRuns;

        try
        {
            earlierRuns = Directory.Exists(folder) ? Directory.GetDirectories(folder) : [];
        }
        catch (Exception unreadable) when (unreadable is IOException or UnauthorizedAccessException)
        {
            return;
        }

        IReadOnlyList<string> running = earlierRuns is [] ? [] : _running();

        foreach (string earlier in earlierRuns)
        {
            if (!running.Any(line => line.Contains(earlier, StringComparison.OrdinalIgnoreCase)))
            {
                TryRemove(earlier);
            }
        }
    }

    /// <summary>Removes the folder, and says whether it is gone.</summary>
    public static bool TryRemove(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }

            return true;
        }
        catch (Exception held) when (held is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static IReadOnlyList<string> RunningEdges()
    {
        if (!OperatingSystem.IsWindows())
        {
            return [];
        }

        List<string> lines = [];

        foreach (Process edge in Process.GetProcessesByName("msedge"))
        {
            using (edge)
            {
                if (ProcessCommandLine.Read(edge.Id) is { } line)
                {
                    lines.Add(line);
                }
            }
        }

        return lines;
    }
}
