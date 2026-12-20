using Theseus.Model.Persistence;

namespace Theseus.Model.Projects;

/// <summary>What each card's last start carried to its session and may not have been read yet, by card, kept across a restart of Theseus.</summary>
public sealed class CarriedAnswerStore
{
    private readonly JsonDocumentStore<Dictionary<string, CarriedAnswer>> _store;
    private readonly Dictionary<string, CarriedAnswer> _carried;
    private readonly HashSet<string> _inherited;

    /// <summary>Opens it over its file.</summary>
    public CarriedAnswerStore(string path, StoreHealth? health = null)
    {
        _store = new JsonDocumentStore<Dictionary<string, CarriedAnswer>>(path, "the answers on their way to a session", StoreFailureMode.ReadOnly, health);
        _carried = new Dictionary<string, CarriedAnswer>(_store.Load() ?? [], StringComparer.OrdinalIgnoreCase);
        _inherited = new HashSet<string>(_carried.Keys, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>What a card's last start carried, or null.</summary>
    public CarriedAnswer? Of(string cardKey) => _carried.GetValueOrDefault(cardKey);

    /// <summary>Whether that start was made before Theseus last started, so nothing will say how it ended.</summary>
    public bool IsInherited(string cardKey) => _inherited.Contains(cardKey);

    /// <summary>Keeps what a card's start carries, in place of what its last one did.</summary>
    public void Keep(string cardKey, CarriedAnswer answer)
    {
        _inherited.Remove(cardKey);
        _carried[cardKey] = answer;
        _store.Save(_carried);
    }

    /// <summary>Notes when the session a card's start opened began.</summary>
    public void Opened(string cardKey, DateTimeOffset atUtc)
    {
        if (Of(cardKey) is { } carried && carried.AtUtc < atUtc)
        {
            _carried[cardKey] = carried with { AtUtc = atUtc };
            _store.Save(_carried);
        }
    }

    /// <summary>Forgets what a card's start carried: it was read, or waits again.</summary>
    public void Forget(string cardKey)
    {
        _inherited.Remove(cardKey);

        if (_carried.Remove(cardKey))
        {
            _store.Save(_carried);
        }
    }
}
