using System.Runtime.InteropServices;
using Theseus.Model.Resources;

namespace Theseus.Tests.Performance;

/// <summary>
/// Loads the machine the way the factory does: every processor busy, memory taken down towards a floor it never passes,
/// and the disk kept writing and reading with a queue. Stopped by disposing; everything it took is given back.
/// </summary>
internal sealed class LoadGenerator : IDisposable
{
    private const int Chunk = 256 * 1024 * 1024;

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
            _work.Add(Task.Factory.StartNew(Spin, TaskCreationOptions.LongRunning));
        }

        _work.Add(Task.Factory.StartNew(() => TakeMemory(memoryFloorBytes), TaskCreationOptions.LongRunning));

        for (int writer = 0; writer < 4; writer++)
        {
            int index = writer;
            _work.Add(Task.Factory.StartNew(() => Churn(index), TaskCreationOptions.LongRunning));
        }
    }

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

    private void Spin()
    {
        double sink = 0;

        while (!_stop.IsCancellationRequested)
        {
            for (int each = 0; each < 100_000; each++)
            {
                sink += Math.Sqrt(each);
            }
        }

        GC.KeepAlive(sink);
    }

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

    private void Churn(int index)
    {
        byte[] block = new byte[1024 * 1024];
        Random.Shared.NextBytes(block);
        string path = Path.Combine(_folder, $"churn-{index}.bin");

        while (!_stop.IsCancellationRequested)
        {
            using (FileStream write = new(path, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                for (int each = 0; each < 64 && !_stop.IsCancellationRequested; each++)
                {
                    write.Write(block);
                }
            }

            using FileStream read = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan);
            int got;

            do
            {
                got = read.Read(block);
            }
            while (got > 0 && !_stop.IsCancellationRequested);
        }
    }
}
