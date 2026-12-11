namespace Theseus.Model.Board;

/// <summary>What the filter reads of a card.</summary>
/// <param name="SinceLastSession">How long ago its last session was known to be open; null when it never had one.</param>
public sealed record FilterableCard(SearchableCard Text, bool IsLive, bool WaitsOnOwner, TimeSpan? SinceLastSession)
{
    /// <summary>What Active only keeps, on the board, in a project and on its tab alike.</summary>
    public bool IsActive => IsLive || WaitsOnOwner;

    public TimeSpan? SinceWorkedOn => IsLive ? TimeSpan.Zero : SinceLastSession;
}
