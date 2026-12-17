namespace Theseus.Model.Board;

public sealed record FilterableCard(SearchableCard Text, bool IsLive, bool WaitsOnOwner, TimeSpan? SinceLastSession)
{
    // The one definition of Active: what Active only keeps, on the board, in a project and on its tab alike.
    public bool IsActive => IsLive || WaitsOnOwner;

    public TimeSpan? SinceWorkedOn => IsLive ? TimeSpan.Zero : SinceLastSession;
}
