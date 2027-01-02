using System.Collections.Concurrent;
using Theseus.Model.Persistence;

namespace Theseus.Model.Projects;

/// <summary>What each card's last start carried to its session and may not have been read yet, by card, kept across a restart of Theseus. Safe on any thread.</summary>
public sealed class CarriedAnswerStore
{
    private readonly JsonDocumentStore<Dictionary<string, CarriedAnswer>> _store;
    private readonly ConcurrentDictionary<string, CarriedAnswer> _carried;
    private readonly ConcurrentDictionary<string, bool> _inherited;
    private readonly Lock _writing = new();

    /// <summary>Opens it over its file.</summary>
    public CarriedAnswerStore(string path, StoreHealth? health = null)
    {
        _store = new JsonDocumentStore<Dictionary<string, CarriedAnswer>>(path, "the answers on their way to a session", StoreFailureMode.ReadOnly, health);
        _carried = new ConcurrentDictionary<string, CarriedAnswer>(_store.Load() ?? [], StringComparer.OrdinalIgnoreCase);
        Saves = new SavesInTurn(() => _store.Queue(new Dictionary<string, CarriedAnswer>(_carried, StringComparer.OrdinalIgnoreCase)), _store);
        _inherited = new ConcurrentDictionary<string, bool>(_carried.Keys.Select(key => KeyValuePair.Create(key, true)), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Writes what is carried to its file after each change.</summary>
    public SavesInTurn Saves { get; }

    /// <summary>What a card's last start carried, or null.</summary>
    public CarriedAnswer? Of(string cardKey) => _carried.GetValueOrDefault(cardKey);

    /// <summary>Whether that start was made before Theseus last started, so nothing will say how it ended.</summary>
    public bool IsInherited(string cardKey) => _inherited.ContainsKey(cardKey);

    /// <summary>Keeps what a card's start carries, in place of what its last one did.</summary>
    public void Keep(string cardKey, CarriedAnswer answer)
    {
        lock (_writing)
        {
            _inherited.TryRemove(cardKey, out _);
            _carried[cardKey] = answer;
        }

        Saves.Save();
    }

    /// <summary>Notes when the session a card's start opened began.</summary>
    public void Opened(string cardKey, DateTimeOffset atUtc)
    {
        if (Of(cardKey) is not { } known || known.AtUtc >= atUtc)
        {
            return;
        }

        lock (_writing)
        {
            if (Of(cardKey) is not { } carried || carried.AtUtc >= atUtc)
            {
                return;
            }

            _carried[cardKey] = carried with { AtUtc = atUtc };
        }

        Saves.Save();
    }

    /// <summary>Forgets what a card's start carried: it was read, or waits again.</summary>
    public void Forget(string cardKey)
    {
        lock (_writing)
        {
            _inherited.TryRemove(cardKey, out _);

            if (!_carried.TryRemove(cardKey, out _))
            {
                return;
            }
        }

        Saves.Save();
    }
}
