using Theseus.Model.Domain;
using Theseus.Model.Links;

namespace Theseus.App.Services;

/// <summary>The cards at work on a board read once: running, being checked by a card that runs, or waiting for a report to be accepted.</summary>
public sealed class CardsAtWork
{
    private readonly HashSet<string> _atWork;
    private readonly Dictionary<string, DateTimeOffset?> _started;

    /// <summary>Reads the board.</summary>
    public CardsAtWork(ProjectWatchShell shell)
    {
        ArgumentNullException.ThrowIfNull(shell);

        IReadOnlyList<BoardSnapshotCard> running = [.. shell.Cards().Where(card => shell.IsRunning(card.Key))];
        _atWork = new HashSet<string>(
        [
            .. running.Select(card => card.Key),
            .. running.Select(card => card.Workstream.ChecksFor).OfType<string>(),
            .. shell.Links().Where(link => link is { IsActive: true, Kind: LinkKind.ReportsBack, LatestReport: not null, SatisfiedUtc: null, ReportIsRejected: false })
                .Select(link => link.From),
        ], StringComparer.OrdinalIgnoreCase);
        _started = shell.Cards().ToDictionary(card => card.Key, card => card.LastRunStartedUtc, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Whether a card is at work.</summary>
    public bool Has(string card) => _atWork.Contains(card);

    /// <summary>When a card's newest run started, or null when it has not run.</summary>
    public DateTimeOffset? LastStartedUtc(string card) => _started.GetValueOrDefault(card);
}
