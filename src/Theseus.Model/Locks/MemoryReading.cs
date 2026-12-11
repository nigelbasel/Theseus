namespace Theseus.Model.Locks;

public sealed record MemoryReading(long FreeBytes, long TotalBytes)
{
    public string Text => $"{new MemorySize(FreeBytes)} free of {new MemorySize(TotalBytes)}";
}
