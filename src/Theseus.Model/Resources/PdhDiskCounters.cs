using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Theseus.Model.Resources;

/// <summary>
/// How busy the physical disks are, through PDH, without admin. One query is kept open, as the processor counters keep
/// theirs. Busy is read as the complement of idle time, since "% Disk Time" adds the disks' queues and passes 100. Busy
/// is a rate, so the first read after opening has nothing to give. A failure is told once and gives no reading after.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class PdhDiskCounters : IDisposable
{
    private const uint FormatDouble = 0x00000200;
    private const uint ValidData = 0;
    private const uint NewData = 1;

    private readonly Lock _gate = new();
    private IntPtr _query;
    private IntPtr _idle;
    private IntPtr _queue;
    private bool _primed;
    private readonly Action<string> _failed;
    private bool _broken;

    /// <summary>Creates the counters; <paramref name="failed"/> is told, once, why they stopped giving readings.</summary>
    public PdhDiskCounters(Action<string> failed)
    {
        _failed = failed;
    }

    /// <summary>The disks now, or null before the second read or once the counters have failed.</summary>
    public DiskLoad? Read()
    {
        lock (_gate)
        {
            if (_broken || (_query == IntPtr.Zero && !Open()))
            {
                return null;
            }

            uint collected = PdhCollectQueryData(_query);

            if (collected != 0)
            {
                return PdhStatus.IsTemporary(collected) ? null : Fail($"could not be collected (0x{collected:X8})");
            }

            if (!_primed)
            {
                _primed = true;

                return null;
            }

            return Value(_idle) is { } idle && Value(_queue) is { } queue
                ? new DiskLoad(Math.Clamp(100 - idle, 0, 100), Math.Max(0, queue))
                : null;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_gate)
        {
            Close();
        }
    }

    private bool Open()
    {
        if (PdhOpenQuery(null, IntPtr.Zero, out _query) != 0
            || PdhAddEnglishCounter(_query, @"\PhysicalDisk(_Total)\% Idle Time", IntPtr.Zero, out _idle) != 0
            || PdhAddEnglishCounter(_query, @"\PhysicalDisk(_Total)\Current Disk Queue Length", IntPtr.Zero, out _queue) != 0)
        {
            Fail("could not be opened");

            return false;
        }

        return true;
    }

    private DiskLoad? Fail(string reason)
    {
        if (!_broken)
        {
            _failed(reason);
        }

        _broken = true;
        Close();

        return null;
    }

    private void Close()
    {
        if (_query != IntPtr.Zero)
        {
            PdhCloseQuery(_query);
            _query = IntPtr.Zero;
        }
    }

    private static double? Value(IntPtr counter) =>
        PdhGetFormattedCounterValue(counter, FormatDouble, out _, out CounterValue value) == 0 && value.Status is ValidData or NewData
            ? value.Double
            : null;

    [StructLayout(LayoutKind.Explicit)]
    private struct CounterValue
    {
        [FieldOffset(0)]
        public uint Status;

        [FieldOffset(8)]
        public double Double;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? dataSource, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll")]
    private static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, out uint type, out CounterValue value);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}
