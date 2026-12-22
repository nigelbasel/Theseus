namespace Theseus.Model.Locks;

/// <summary>Queued requests granted since the book last handed them out, for telling the sessions that queued them.</summary>
public sealed class ToldGrants
{
    private readonly List<LockGrantNotice> _notices = [];

    public void Add(LockTicket ticket, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(ticket);

        if (ticket is { Told: true, Card: { } card, Owner: { } owner, ReservedUntilUtc: { } until })
        {
            _notices.Add(new LockGrantNotice(ticket.Token, card, owner, ticket.Lock, ticket.Purpose, ticket.Command, now, until) { Scenario = ticket.Scenario });
        }
    }

    /// <summary>Drops the notice for a request whose answer carried its token, so its session is not told twice.</summary>
    public void Withdraw(string token) => _notices.RemoveAll(notice => notice.Token == token);

    public IReadOnlyList<LockGrantNotice> TakeAll()
    {
        List<LockGrantNotice> taken = [.. _notices];
        _notices.Clear();

        return taken;
    }
}
