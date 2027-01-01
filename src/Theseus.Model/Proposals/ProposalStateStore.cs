using Theseus.Model.Persistence;

namespace Theseus.Model.Proposals;

/// <summary>
/// <c>proposals.json</c>: every proposal, decided ones included, rewritten whole on each change. A file that is there but
/// cannot be read opens with no proposals and is never saved over until the owner chooses what to do.
/// </summary>
public sealed class ProposalStateStore : IDeferredWrite
{
    private readonly JsonDocumentStore<List<WorkstreamProposal>> _store;

    /// <summary>Creates a store over a file.</summary>
    public ProposalStateStore(string filePath, StoreHealth? health = null)
    {
        FilePath = filePath;
        _store = new JsonDocumentStore<List<WorkstreamProposal>>(filePath, "the proposals for new workstreams", StoreFailureMode.ReadOnly, health);
    }

    /// <summary>Where it is kept.</summary>
    public string FilePath { get; }


    /// <summary>Every proposal in the file.</summary>
    public IReadOnlyList<WorkstreamProposal> Load() =>
        _store.Load() ?? [];

    /// <summary>Queues these proposals to replace the file's; false when the file refuses every save.</summary>
    public bool Queue(IReadOnlyList<WorkstreamProposal> proposals) => _store.Queue([.. proposals]);

    /// <inheritdoc />
    public bool Flush() => _store.Flush();
}
