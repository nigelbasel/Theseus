namespace Theseus.Model.Resources;

/// <summary>What one kind of process uses across the machine.</summary>
/// <param name="Name">The kind, as the status bar names it.</param>
/// <param name="Count">How many of its processes are running.</param>
/// <param name="CpuPercent">Its share of all the processors.</param>
/// <param name="PrivateBytes">The memory its processes hold that no other process shares.</param>
/// <param name="IoPerSecond">The I/O requests its processes make each second.</param>
public sealed record ProcessGroupLoad(string Name, int Count, double CpuPercent, long PrivateBytes, double IoPerSecond);
