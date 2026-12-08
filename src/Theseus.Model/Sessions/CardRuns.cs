using Theseus.Model.Domain;

namespace Theseus.Model.Sessions;

/// <summary>
/// The run log grouped by card, read once, so asking each card for its runs costs a lookup rather than a pass over every
/// run the machine has ever had.
/// </summary>
public sealed class CardRuns
{
    private readonly Dictionary<string, List<SessionRun>> _byCard;

    private CardRuns(Dictionary<string, List<SessionRun>> byCard) => _byCard = byCard;

    /// <summary>Groups <paramref name="runs"/> by card, keeping the log's order within each card.</summary>
    public static CardRuns Of(IReadOnlyList<SessionRun> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);

        Dictionary<string, List<SessionRun>> byCard = new(StringComparer.OrdinalIgnoreCase);

        foreach (SessionRun run in runs)
        {
            if (!byCard.TryGetValue(run.WorkstreamKey, out List<SessionRun>? own))
            {
                own = [];
                byCard[run.WorkstreamKey] = own;
            }

            own.Add(run);
        }

        return new CardRuns(byCard);
    }

    /// <summary>The runs of the card with this key; none when it has never run.</summary>
    public IReadOnlyList<SessionRun> For(string cardKey) => _byCard.TryGetValue(cardKey, out List<SessionRun>? own) ? own : [];
}
