using System.Globalization;

namespace Theseus.Model.Resources;

/// <summary>
/// One sample of the machine's load: the processors, memory, disks and the kinds of process using them. Memory or disk
/// is null when Windows did not give a reading.
/// </summary>
/// <param name="CpuPercent">How busy the processors are.</param>
/// <param name="Memory">The machine's memory, or null.</param>
/// <param name="Disk">The disks, or null.</param>
/// <param name="Groups">The kinds of process running, busiest first.</param>
public sealed record LoadSample(double CpuPercent, MemoryStatus? Memory, DiskLoad? Disk, IReadOnlyList<ProcessGroupLoad> Groups)
{
    private const double Gigabyte = 1024.0 * 1024 * 1024;

    /// <summary>The sample as one line of the load log.</summary>
    public string Line()
    {
        List<string> parts = [string.Create(CultureInfo.InvariantCulture, $"processor {CpuPercent:0}%")];

        if (Memory is { } memory)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture,
                $"available {memory.AvailableBytes / Gigabyte:0.0} of {memory.TotalBytes / Gigabyte:0.0} GB, committed {memory.CommittedBytes / Gigabyte:0.0} of {memory.CommitLimitBytes / Gigabyte:0.0} GB"));
        }

        if (Disk is { } disk)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"disk {disk.BusyPercent:0}% queue {disk.Queue:0}"));
        }

        string groups = string.Join(", ", Groups.Select(group => string.Create(CultureInfo.InvariantCulture,
            $"{group.Name} {group.Count} at {group.CpuPercent:0}% {group.PrivateBytes / Gigabyte:0.0} GB")));

        return string.Join(", ", parts) + (groups.Length > 0 ? "; " + groups : string.Empty);
    }
}
