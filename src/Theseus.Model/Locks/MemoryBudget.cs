namespace Theseus.Model.Locks;

/// <summary>
/// The memory one pass over the queue may grant: what is free, less the floor, less what runs already granted are still
/// expected to take. Runs are admitted in queue order; once one does not fit, no later run is, so a large suite is not
/// passed for ever by small ones.
/// </summary>
public sealed class MemoryBudget
{
    private readonly MemoryRule _rule;
    private long _available;
    private bool _closed;

    public MemoryBudget(MemoryReading reading, MemoryRule rule, IEnumerable<LockTicket> holders)
    {
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(holders);

        Reading = reading;
        _rule = rule;
        Starting = StillToCome(holders, reading.FreeBytes);
        _available = reading.FreeBytes - rule.FloorBytes - Starting;
    }

    public MemoryReading Reading { get; }

    /// <summary>What the runs already granted are still expected to take.</summary>
    public long Starting { get; }

    /// <summary>Takes the ticket's size from the budget if it fits; whether it was admitted.</summary>
    public bool Admits(LockTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);

        if (!ticket.GrantedByMemory)
        {
            return true;
        }

        long size = _rule.SizeOf(ticket.Purpose);

        if (_closed || size > _available)
        {
            _closed = true;

            return false;
        }

        _available -= size;

        return true;
    }

    /// <summary>
    /// The part of the granted runs' expected sizes that free memory does not yet show them using. Memory one run has
    /// taken is seen by every run granted before it as well, so each fall is counted towards one run only.
    /// </summary>
    private static long StillToCome(IEnumerable<LockTicket> holders, long freeNow)
    {
        long stillToCome = 0;
        long counted = 0;

        foreach (LockTicket holder in holders.OrderByDescending(holder => holder.GrantedUtc))
        {
            if (holder is { ExpectedBytes: { } expected, FreeAtGrantBytes: { } atGrant })
            {
                long taken = Math.Clamp(atGrant - freeNow - counted, 0, expected);
                counted += taken;
                stillToCome += expected - taken;
            }
        }

        return stillToCome;
    }
}
