namespace Theseus.Model.Locks;

/// <summary>The machine's physical memory at one instant.</summary>
public sealed record MemoryReading(long FreeBytes, long TotalBytes);
