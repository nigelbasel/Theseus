using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Theseus.Model.Resources;

/// <summary>The machine's memory, from GlobalMemoryStatusEx: a call that takes microseconds and needs no admin.</summary>
[SupportedOSPlatform("windows")]
public sealed class SystemMemory
{
    /// <summary>The memory now, or null when Windows refuses.</summary>
    public MemoryStatus? Read()
    {
        MemoryStatusEx status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };

        if (!GlobalMemoryStatusEx(ref status))
        {
            return null;
        }

        return new MemoryStatus((long)status.AvailablePhysical, (long)status.TotalPhysical,
            (long)(status.TotalPageFile - status.AvailablePageFile), (long)status.TotalPageFile);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
}
