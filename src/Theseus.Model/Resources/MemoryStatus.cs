namespace Theseus.Model.Resources;

/// <summary>The machine's memory at one instant.</summary>
/// <param name="AvailableBytes">Physical memory free or quickly freed.</param>
/// <param name="TotalBytes">All physical memory.</param>
/// <param name="CommittedBytes">Memory promised to processes, in physical memory or the page file.</param>
/// <param name="CommitLimitBytes">The most that can be promised: physical memory and the page file together.</param>
public sealed record MemoryStatus(long AvailableBytes, long TotalBytes, long CommittedBytes, long CommitLimitBytes)
{
    /// <summary>How much of the commit limit is promised.</summary>
    public double CommitPercent => CommitLimitBytes <= 0 ? 0 : 100.0 * CommittedBytes / CommitLimitBytes;
}
