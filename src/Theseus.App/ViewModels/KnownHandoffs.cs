using Theseus.Model.Domain;

namespace Theseus.App.ViewModels;

/// <summary>
/// The handover notes last found for each card. Finding them searches the card's folders, so it is done in the background
/// and only what was found is used on the window's thread.
/// </summary>
public sealed class KnownHandoffs
{
    private IReadOnlyDictionary<string, (Workstream Workstream, string Path)> _found = new Dictionary<string, (Workstream, string)>();

    /// <summary>Takes what a background reading found, or keeps what was found before when there was none.</summary>
    public KnownHandoffs Take(LifecycleReading? reading)
    {
        _found = reading?.Handoffs ?? _found;

        return this;
    }

    /// <summary>The notes of each of the <paramref name="cards"/> they are known for. A card whose folders have not been searched is left out.</summary>
    public Dictionary<WorkstreamCardViewModel, string> Of(IEnumerable<WorkstreamCardViewModel> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);

        Dictionary<WorkstreamCardViewModel, string> known = [];

        foreach (WorkstreamCardViewModel card in cards)
        {
            if (PathOf(card.Workstream) is { } path)
            {
                known.Add(card, path);
            }
        }

        return known;
    }

    /// <summary>Every one of the <paramref name="cards"/> with its notes, empty where they are not known.</summary>
    public Dictionary<WorkstreamCardViewModel, string> OrEmpty(IEnumerable<WorkstreamCardViewModel> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);

        return cards.ToDictionary(card => card, card => PathOf(card.Workstream) ?? string.Empty);
    }

    private string? PathOf(Workstream workstream)
    {
        if (!string.IsNullOrWhiteSpace(workstream.StatusDocumentPath))
        {
            return workstream.StatusDocumentPath;
        }

        return _found.TryGetValue(workstream.Key, out (Workstream Workstream, string Path) found) && IsSearchedAlike(found.Workstream, workstream)
            ? found.Path
            : null;
    }

    private static bool IsSearchedAlike(Workstream searched, Workstream workstream) =>
        string.IsNullOrWhiteSpace(searched.StatusDocumentPath)
        && searched.Title == workstream.Title
        && searched.WorkingDirectory == workstream.WorkingDirectory
        && searched.AddDirectories.SequenceEqual(workstream.AddDirectories);
}
