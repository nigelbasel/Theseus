namespace Theseus.Model.Locks;

/// <summary>A program and the memory its processes hold together, such as the WSL machine Docker's containers run in.</summary>
public sealed record MemoryConsumer(string Name, long Bytes);
