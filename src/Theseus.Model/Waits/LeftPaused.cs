using System.Text.Json;
using Theseus.Model.Persistence;

namespace Theseus.Model.Waits;

/// <summary>
/// The pauses the owner chose to leave, by card: the time of the pause he answered "Leave it paused" to. Its question
/// is not asked again until the card is paused again.
/// </summary>
public sealed class LeftPaused
{
    private readonly JsonDocumentStore<Dictionary<string, DateTimeOffset>> _store;
    private Dictionary<string, DateTimeOffset>? _left;

    /// <summary>Creates the record over its file, read when first asked.</summary>
    public LeftPaused(string path, StoreHealth? health = null)
    {
        _store = new JsonDocumentStore<Dictionary<string, DateTimeOffset>>(path, "the pauses you chose to leave", StoreFailureMode.ReadOnly, health, options: JsonSerializerOptions.Default);
        Saves = new SavesInTurn(() => _store.Queue(Left()), _store);
    }

    /// <summary>Writes the record to its file after each change.</summary>
    public SavesInTurn Saves { get; }

    /// <summary>Reads the file now, so that no later call waits for the disk.</summary>
    public void ReadAhead() => _store.Load();

    /// <summary>Whether the owner left this card's pause, the one that began at this time or a later one.</summary>
    public bool IsLeft(string cardKey, DateTimeOffset pausedUtc) => Left().TryGetValue(cardKey, out DateTimeOffset at) && at >= pausedUtc;

    /// <summary>Records that the owner left the card's pause that began at this time.</summary>
    public void Leave(string cardKey, DateTimeOffset pausedUtc)
    {
        Dictionary<string, DateTimeOffset> left = Left();
        left[cardKey] = pausedUtc;
        Saves.Save();
    }

    private Dictionary<string, DateTimeOffset> Left() =>
        _left ??= new Dictionary<string, DateTimeOffset>(
            _store.Load() ?? [],
            StringComparer.OrdinalIgnoreCase);
}
