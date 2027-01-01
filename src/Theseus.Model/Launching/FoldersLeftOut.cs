using Theseus.Model.Domain;

namespace Theseus.Model.Launching;

/// <summary>Folders a card lists that a start left out, because they no longer exist.</summary>
public sealed record FoldersLeftOut(IReadOnlyList<string> Gone)
{
    /// <summary>The card's event for the start; the reason comes first, since a path has a colon in it.</summary>
    public CardEvent EventFor(string cardKey, DateTimeOffset at)
    {
        string reason = Gone.Count == 1 ? "a folder that no longer exists" : "folders that no longer exist";

        return new CardEvent(at, cardKey, $"Started without {reason}: {string.Join(", ", Gone)}") { Kind = CardEventKind.FoldersLeftOut };
    }
}
