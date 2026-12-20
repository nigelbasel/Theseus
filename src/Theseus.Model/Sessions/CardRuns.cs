using Theseus.Model.Domain;

namespace Theseus.Model.Sessions;

/// <summary>
/// The run log grouped by card, read once, so asking each card for its runs costs a lookup rather than a pass over every
/// run the machine has ever had.
/// </summary>
public sealed class CardRuns
{
    private readonly Dictionary<string, List<SessionRun>> _byCard = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Groups <paramref name="runs"/> by card, keeping the log's order within each card.</summary>
    public CardRuns(IReadOnlyList<SessionRun> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);

        foreach (SessionRun run in runs)
        {
            if (!_byCard.TryGetValue(run.WorkstreamKey, out List<SessionRun>? own))
            {
                own = [];
                _byCard[run.WorkstreamKey] = own;
            }

            own.Add(run);
        }
    }

    /// <summary>The runs of the card with this key; none when it has never run.</summary>
    public IReadOnlyList<SessionRun> For(string cardKey) => _byCard.TryGetValue(cardKey, out List<SessionRun>? own) ? own : [];

    /// <summary>
    /// When a session of the card was last known to be open: its latest ending, or the start of a run whose ending was
    /// never seen. Null when it has never run.
    /// </summary>
    public DateTimeOffset? LastOpenUtc(string cardKey) => For(cardKey).Max(run => (DateTimeOffset?)(run.EndedUtc ?? run.StartedUtc));
}
