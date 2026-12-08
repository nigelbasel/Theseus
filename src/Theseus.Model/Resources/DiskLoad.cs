namespace Theseus.Model.Resources;

/// <summary>How busy the machine's physical disks are, together.</summary>
/// <param name="BusyPercent">The share of time some disk was not idle.</param>
/// <param name="Queue">Requests waiting for a disk at the instant it was read.</param>
public sealed record DiskLoad(double BusyPercent, double Queue);
