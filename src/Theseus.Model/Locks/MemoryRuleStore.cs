using Theseus.Model.Persistence;

namespace Theseus.Model.Locks;

/// <summary>
/// <c>lock-memory.json</c>: the floor and the suite sizes test runs are granted under, edited by the owner. A missing or
/// unreadable file means the defaults.
/// </summary>
public sealed class MemoryRuleStore
{
    private readonly JsonDocumentStore<MemoryRule> _store;

    public MemoryRuleStore(string filePath, StoreHealth? health = null) =>
        _store = new JsonDocumentStore<MemoryRule>(filePath, "the memory rule for test runs", StoreFailureMode.Defaults, health);

    public MemoryRule Load() => _store.Load() ?? MemoryRule.Default;
}
