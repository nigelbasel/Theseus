using System.Globalization;

namespace Theseus.Model.Resources;

/// <summary>
/// Decides from samples a few seconds apart whether the machine is under pressure: the processors nearly all busy, memory
/// nearly gone or nearly all promised, or the disks busy with a queue. One strained sample is a spike, so pressure begins
/// after several in a row and ends only after a longer run of clear ones, and the board does not flicker between the two.
/// </summary>
public sealed class PressureWatch
{
    /// <summary>Processor use at or over which a sample is strained.</summary>
    public const double BusyProcessor = 90;

    /// <summary>Share of the commit limit promised at or over which a sample is strained.</summary>
    public const double FullCommit = 90;

    /// <summary>Disk busy share at or over which, with a queue, a sample is strained.</summary>
    public const double BusyDisk = 90;

    /// <summary>Requests waiting at or over which a busy disk is strained.</summary>
    public const double DiskQueue = 4;

    /// <summary>Strained samples in a row that begin pressure.</summary>
    public const int ToBegin = 3;

    /// <summary>Clear samples in a row that end it.</summary>
    public const int ToEnd = 6;

    private const double Gigabyte = 1024.0 * 1024 * 1024;

    /// <summary>The least time between background refreshes while under pressure.</summary>
    public static readonly TimeSpan RefreshGap = TimeSpan.FromSeconds(10);

    /// <summary>Free memory under which a sample is strained.</summary>
    public static readonly long LowMemoryBytes = 4L * 1024 * 1024 * 1024;

    private int _strained;
    private int _clear;
    private bool _under;

    /// <summary>Whether the machine is under pressure as of the last sample.</summary>
    public bool UnderPressure => _under;

    /// <summary>Takes a sample and says where things stand.</summary>
    public PressureState Observe(LoadSample sample)
    {
        ArgumentNullException.ThrowIfNull(sample);

        string? strain = StrainOf(sample);
        bool was = _under;

        if (strain is not null)
        {
            _strained++;
            _clear = 0;
            _under |= _strained >= ToBegin;
        }
        else
        {
            _clear++;
            _strained = 0;
            _under &= _clear < ToEnd;
        }

        return new PressureState(_under, _under && !was, was && !_under, _under ? strain ?? "it is easing" : string.Empty);
    }

    private static string? StrainOf(LoadSample sample)
    {
        if (sample.Memory is { } memory && memory.AvailableBytes < LowMemoryBytes)
        {
            return Text($"{memory.AvailableBytes / Gigabyte:0.0} GB of memory free") + MostMemory(sample);
        }

        if (sample.Memory is { } promised && promised.CommitPercent >= FullCommit)
        {
            return Text($"{promised.CommitPercent:0}% of memory promised") + MostMemory(sample);
        }

        if (sample.CpuPercent >= BusyProcessor)
        {
            return Text($"processor {sample.CpuPercent:0}% busy")
                   + (sample.Groups.MaxBy(group => group.CpuPercent) is { } busiest
                       ? Text($", most of it {busiest.Name} ({busiest.CpuPercent:0}%)")
                       : string.Empty);
        }

        if (sample.Disk is { } disk && disk.BusyPercent >= BusyDisk && disk.Queue >= DiskQueue)
        {
            return Text($"disk {disk.BusyPercent:0}% busy with {disk.Queue:0} waiting")
                   + (sample.Groups.MaxBy(group => group.IoPerSecond) is { IoPerSecond: > 0 } busiest
                       ? Text($", most of it {busiest.Name}")
                       : string.Empty);
        }

        return null;
    }

    private static string MostMemory(LoadSample sample) =>
        sample.Groups.MaxBy(group => group.PrivateBytes) is { } largest
            ? Text($", most held by {largest.Name} ({largest.PrivateBytes / Gigabyte:0.0} GB)")
            : string.Empty;

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
