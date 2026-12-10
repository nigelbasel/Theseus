using Theseus.Model.Abstractions;
using Theseus.Model.Domain;

namespace Theseus.Model.Persistence;

/// <inheritdoc />
public sealed class BoardStore : IBoardRepository, IDeferredWrite
{
    private readonly JsonDocumentStore<List<WorkstreamSidecar>> _store;

    /// <summary>Creates a store over a <c>board.json</c> file. Unreadable, it opens empty and refuses every save.</summary>
    public BoardStore(string path, StoreHealth? health = null, Durability durability = Durability.Durable) =>
        _store = new JsonDocumentStore<List<WorkstreamSidecar>>(path, "the board's card placements", StoreFailureMode.ReadOnly, health,
            durability: durability);

    /// <inheritdoc />
    public IReadOnlyList<WorkstreamSidecar> Read() => _store.Load() ?? [];

    /// <inheritdoc />
    public void Write(IReadOnlyList<WorkstreamSidecar> sidecars)
    {
        ArgumentNullException.ThrowIfNull(sidecars);
        _store.Save([.. sidecars]);
    }

    /// <inheritdoc />
    public void Flush() => _store.Flush();
}
