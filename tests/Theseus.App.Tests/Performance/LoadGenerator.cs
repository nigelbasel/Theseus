using System.Runtime.InteropServices;
using Theseus.Model.Resources;

namespace Theseus.Tests.Performance;

/// <summary>
/// Tops the machine up to the recorded working day, counting what is already running: the processors to
/// <see cref="ProcessorTarget"/>, the disk to <see cref="DiskBusyTarget"/>, free memory down to a floor it never passes.
/// It adds only the shortfall, so a machine the factory already loads is not loaded twice over. Stopped by disposing;
/// everything it took is given back.
/// </summary>
internal sealed class LoadGenerator : IDisposable
{
    /// <summary>Machine processor use it keeps up to, between the recorded day's median (77%) and its 95th centile (100%).</summary>
    public const double ProcessorTarget = 90;

    /// <summary>Disk busy share it keeps up to: the recorded day's 95th centile.</summary>
    public const double DiskBusyTarget = 10;

    private const int Chunk = 256 * 1024 * 1024;
    private static readonly TimeSpan Look = TimeSpan.FromSeconds(1);

    private int _spinning;
    private volatile bool _diskBelowTarget = true;

    private readonly CancellationTokenSource _stop = new();
    private readonly List<Task> _work = [];
    private readonly List<nint> _held = [];
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"theseus-soak-disk-{Guid.NewGuid():N}");

    /// <summary>Starts loading; memory is taken until free memory reaches <paramref name="memoryFloorBytes"/>.</summary>
    public LoadGenerator(long memoryFloorBytes)
    {
        Directory.CreateDirectory(_folder);

        for (int processor = 0; processor < Environment.ProcessorCount; processor++)
        {
            int index = processor;
            _work.Add(Task.Factory.StartNew(() => Spin(index), TaskCreationOptions.LongRunning));
        }

        _work.Add(Task.Factory.StartNew(() => TakeMemory(memoryFloorBytes), TaskCreationOptions.LongRunning));
        _work.Add(Task.Factory.StartNew(Churn, TaskCreationOptions.LongRunning));
        _work.Add(Task.Factory.StartNew(Steer, TaskCreationOptions.LongRunning));
    }

    /// <summary>The targets, for the report.</summary>
    public static string Targets =>
        $"topped up to {ProcessorTarget:0}% processor and {DiskBusyTarget:0}% disk busy";

    /// <summary>How much memory it holds.</summary>
    public long HeldBytes => (long)_held.Count * Chunk;

    /// <inheritdoc />
    public void Dispose()
    {
        _stop.Cancel();
        Task.WaitAll([.. _work], TimeSpan.FromSeconds(30));

        foreach (nint block in _held)
        {
            Marshal.FreeHGlobal(block);
        }

        _held.Clear();
        Directory.Delete(_folder, recursive: true);
        _stop.Dispose();
    }

    private void Spin(int index)
    {
        double sink = 0;

        while (!_stop.IsCancellationRequested)
        {
            if (index >= Volatile.Read(ref _spinning))
            {
                _stop.Token.WaitHandle.WaitOne(TimeSpan.FromMilliseconds(100));

                continue;
            }

            for (int each = 0; each < 100_000; each++)
            {
                sink += Math.Sqrt(each);
            }
        }

        GC.KeepAlive(sink);
    }

    private void Steer()
    {
        using PdhDiskCounters disk = new(_ => { });
        (long Idle, long Busy)? before = Times();

        while (!_stop.Token.WaitHandle.WaitOne(Look))
        {
            (long Idle, long Busy)? now = Times();

            if (before is { } was && now is { } current && current.Busy + current.Idle - was.Busy - was.Idle is > 0 and long total)
            {
                double used = 100.0 * (current.Busy - was.Busy) / total;
                int step = (int)Math.Round((ProcessorTarget - used) / 100 * Environment.ProcessorCount);
                Volatile.Write(ref _spinning, Math.Clamp(Volatile.Read(ref _spinning) + step, 0, Environment.ProcessorCount));
            }

            before = now;
            _diskBelowTarget = disk.Read() is not { } load || load.BusyPercent < DiskBusyTarget;
        }
    }

    private static (long Idle, long Busy)? Times()
    {
        if (!GetSystemTimes(out long idle, out long kernel, out long user))
        {
            return null;
        }

        return (idle, kernel + user - idle);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    private void TakeMemory(long floorBytes)
    {
        SystemMemory memory = new();

        while (!_stop.IsCancellationRequested)
        {
            if (memory.Read() is { } status && status.AvailableBytes - Chunk > floorBytes)
            {
                nint block = Marshal.AllocHGlobal(Chunk);

                for (int page = 0; page < Chunk; page += 4096)
                {
                    Marshal.WriteByte(block, page, 1);
                }

                _held.Add(block);
            }
            else if (_held.Count > 0 && memory.Read() is { } low && low.AvailableBytes < floorBytes)
            {
                Marshal.FreeHGlobal(_held[^1]);
                _held.RemoveAt(_held.Count - 1);
            }

            _stop.Token.WaitHandle.WaitOne(TimeSpan.FromMilliseconds(500));
        }
    }

    private void Churn()
    {
        byte[] block = new byte[1024 * 1024];
        Random.Shared.NextBytes(block);
        string path = Path.Combine(_folder, "churn.bin");

        while (!_stop.IsCancellationRequested)
        {
            if (!_diskBelowTarget)
            {
                _stop.Token.WaitHandle.WaitOne(TimeSpan.FromMilliseconds(200));

                continue;
            }

            using FileStream write = new(path, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough);

            for (int each = 0; each < 16 && _diskBelowTarget && !_stop.IsCancellationRequested; each++)
            {
                write.Write(block);
            }
        }
    }
}
