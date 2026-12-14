using Theseus.Model.Abstractions;
using Theseus.Model.Domain;

namespace Theseus.Model.Persistence;

/// <summary>The board with every write in the file before it returns, for a migration that must write the cards first.</summary>
public sealed class BoardWrittenAtOnce(BoardStore board) : IBoardRepository
{
    /// <inheritdoc />
    public IReadOnlyList<WorkstreamSidecar> Read() => board.Read();

    /// <inheritdoc />
    public void Write(IReadOnlyList<WorkstreamSidecar> sidecars)
    {
        board.Write(sidecars);
        board.Flush();
    }
}
