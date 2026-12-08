using Theseus.Model.Sessions;

namespace Theseus.Model.Stopping;

/// <summary>The cards whose sessions are running or being started, each judged from its own runs alone.</summary>
public sealed class BusyCardKeys(CardRuns runs, DateTimeOffset nowUtc)
{
    /// <summary>The keys of the busy cards among <paramref name="cards"/>.</summary>
    public HashSet<string> Among(IEnumerable<(string Key, bool IsLive)> cards) =>
        cards.Where(card => HandoffBusy.Of(card.Key, card.IsLive, runs.For(card.Key), nowUtc))
            .Select(card => card.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
