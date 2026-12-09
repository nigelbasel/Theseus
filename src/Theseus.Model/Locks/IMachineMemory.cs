namespace Theseus.Model.Locks;

/// <summary>Reads how much physical memory the machine has free, and what holds the most.</summary>
public interface IMachineMemory
{
    /// <summary>Free and total physical memory now; null when the system will not say.</summary>
    MemoryReading? Read();

    /// <summary>The programs holding the most memory, largest first.</summary>
    IReadOnlyList<MemoryConsumer> Biggest(int count);
}
