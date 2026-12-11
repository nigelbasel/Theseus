using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Theseus.Model.Locks;
using Theseus.Model.Resources;

namespace Theseus.Infrastructure.Platform.Windows;

/// <summary>
/// Free physical memory from Windows, and the programs holding the most, counted by their private working sets, which is
/// how the WSL machine that Docker's containers run in shows its memory.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsMachineMemory : IMachineMemory
{
    private const int StatusSize = 64;
    private const int TotalPhysicalOffset = 8;
    private const int AvailablePhysicalOffset = 16;

    public MemoryReading? Read()
    {
        nint buffer = Marshal.AllocHGlobal(StatusSize);

        try
        {
            Marshal.WriteInt32(buffer, 0, StatusSize);

            return GlobalMemoryStatusEx(buffer)
                ? new MemoryReading(Marshal.ReadInt64(buffer, AvailablePhysicalOffset), Marshal.ReadInt64(buffer, TotalPhysicalOffset))
                : null;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    public IReadOnlyList<MemoryConsumer> Biggest(int count) =>
        [.. new ProcessesByName(SystemProcessTable.Capture().Processes).Groups
            .Select(group => new MemoryConsumer(group.Label, group.PrivateBytes))
            .OrderByDescending(consumer => consumer.Bytes)
            .Take(count)];

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(nint buffer);
}
