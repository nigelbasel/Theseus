namespace Theseus.Model.Locks;

/// <summary>
/// The memory side of the lock book: the last reading, the floor and suite sizes runs are granted under, which requests
/// are held back for memory, and how far free memory fell under each run granted by memory.
/// </summary>
/// <param name="memory">Free memory, which test runs are granted against; without it nothing is held back for memory.</param>
/// <param name="rule">The floor and suite sizes runs are granted under.</param>
public sealed class LockMemory(IMachineMemory? memory, Func<MemoryRule> rule)
{
    private const int BiggestShown = 5;

    private IReadOnlySet<string> _heldBack = new HashSet<string>();

    public MemoryReading? Reading { get; private set; }

    public void Read() => Reading = memory?.Read();

    public void HoldBack(IReadOnlySet<string> tokens) => _heldBack = tokens;

    public bool IsHeldBack(string token) => _heldBack.Contains(token);

    public MemoryBudget? Budget(IReadOnlyList<LockTicket> tickets) =>
        Reading is { } reading ? new MemoryBudget(reading, rule(), tickets.Where(ticket => ticket.IsHolder)) : null;

    /// <summary>Why the ticket waits for memory, without the biggest programs; null when it does not.</summary>
    public MemoryHold? HoldFor(LockTicket? ticket, IReadOnlyList<LockTicket> tickets)
    {
        if (ticket is null || !IsHeldBack(ticket.Token) || Budget(tickets) is not { } budget)
        {
            return null;
        }

        MemoryRule current = rule();

        return new MemoryHold(ticket.Who, ticket.Purpose, budget.Reading, current.FloorBytes, current.SizeOf(ticket.Purpose), budget.Starting, []);
    }

    public MemoryHold? FirstHeldBack(IReadOnlyList<LockTicket> tickets) =>
        HoldFor(tickets.FirstOrDefault(ticket => IsHeldBack(ticket.Token)), tickets);

    /// <summary>The hold with the programs holding the most memory now. Reads the machine, so it is called outside the book's lock.</summary>
    public MemoryHold WithBiggest(MemoryHold hold) => memory is null ? hold : hold with { Biggest = memory.Biggest(BiggestShown) };

    /// <summary>The ticket as granted now: a run granted by memory starts measuring how far free memory falls under it.</summary>
    public LockTicket Granted(LockTicket ticket)
    {
        bool measured = Reading is not null && ticket.GrantedByMemory;

        return ticket with
        {
            ExpectedBytes = measured ? rule().SizeOf(ticket.Purpose) : null,
            FreeAtGrantBytes = measured ? Reading!.FreeBytes : null,
            LowestFreeBytes = measured ? Reading!.FreeBytes : null,
        };
    }

    /// <summary>Lowers each measured ticket's least free memory to the last reading; whether any changed.</summary>
    public bool RecordLowestFree(List<LockTicket> tickets)
    {
        ArgumentNullException.ThrowIfNull(tickets);

        if (Reading is not { } reading)
        {
            return false;
        }

        bool changed = false;

        for (int index = 0; index < tickets.Count; index++)
        {
            if (tickets[index] is { LowestFreeBytes: { } lowest } ticket && reading.FreeBytes < lowest)
            {
                tickets[index] = ticket with { LowestFreeBytes = reading.FreeBytes };
                changed = true;
            }
        }

        return changed;
    }
}
