using Theseus.Model.Persistence;

namespace Theseus.Model.Projects;

/// <summary>
/// The latest accepted text of each workstream's spec. Apart from the acceptances, which are read on every refresh and stay small.
/// </summary>
public sealed class AcceptedSpecTexts
{
    private readonly JsonDocumentStore<List<AcceptedSpecText>> _store;

    /// <summary>Creates a store over a file.</summary>
    public AcceptedSpecTexts(string filePath, StoreHealth? health = null)
    {
        _store = new JsonDocumentStore<List<AcceptedSpecText>>(filePath, "the accepted specs' text", StoreFailureMode.ReadOnly, health);
        Saves = new SavesInTurn(_store);
    }

    /// <summary>Writes the texts to their file after each change.</summary>
    public SavesInTurn Saves { get; }

    /// <summary>Reads the file now, so that no later call waits for the disk.</summary>
    public void ReadAhead() => _store.Load();

    /// <summary>Keeps a spec's text, in place of the workstream's last.</summary>
    public void Keep(SpecAtGate spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        Saves.Save(() => _store.Queue([.. (_store.Load() ?? []).Where(kept => !IsOf(kept, spec.Project, spec.Slug)),
            new AcceptedSpecText(spec.Project, spec.Slug, spec.ContentHash, spec.Text)]));
    }

    /// <summary>What a reviewer compares a workstream's change with.</summary>
    /// <param name="accepted">The owner's latest acceptance of its spec, or null.</param>
    /// <param name="current">Its spec as its file has it, or null.</param>
    public SpecForReview ForReview(SpecAcceptance? accepted, string? current)
    {
        if (accepted is null)
        {
            return SpecForReview.None;
        }

        string? text = current is not null && accepted.IsOf(SpecIdentity.Hash(current)) ? current : Kept(accepted);

        return new SpecForReview(accepted.ContentHash.Length >= 7 ? accepted.ContentHash[..7] : accepted.ContentHash, text);
    }

    private string? Kept(SpecAcceptance accepted) =>
        (_store.Load() ?? []).LastOrDefault(kept => IsOf(kept, accepted.Project, accepted.Slug) && accepted.IsOf(kept.ContentHash))?.Text;

    private static bool IsOf(AcceptedSpecText kept, string project, string slug) =>
        string.Equals(kept.Project, project, StringComparison.OrdinalIgnoreCase) && string.Equals(kept.Slug, slug, StringComparison.OrdinalIgnoreCase);
}
