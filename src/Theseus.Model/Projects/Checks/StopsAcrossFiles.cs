namespace Theseus.Model.Projects;

/// <summary>
/// The places where shared code may leave out a test that runs it from any file of a change, followed from name to name through
/// every file as it was. Only the code that leads to such a place is kept, so a change with none costs nothing.
/// </summary>
public sealed class StopsAcrossFiles
{
    private readonly ILookup<string, SharedPiece> _leading;

    /// <summary>Finds them.</summary>
    /// <param name="files">Every file, as it was.</param>
    public StopsAcrossFiles(IReadOnlyList<WrittenTests> files)
    {
        List<SharedPiece> pieces = [.. files.SelectMany(file => file.Pieces).Where(piece => piece.RunElsewhereBy is not null)];
        ILookup<string, SharedPiece> byWord = pieces.SelectMany(piece => piece.Words.Select(word => (Word: Plain(word), Piece: piece))).ToLookup(each => each.Word, each => each.Piece);
        HashSet<SharedPiece> leading = new(ReferenceEqualityComparer.Instance);
        Stack<SharedPiece> next = new(pieces.Where(piece => piece.Stops.Count > 0));

        while (next.TryPop(out SharedPiece? piece))
        {
            if (leading.Add(piece))
            {
                foreach (SharedPiece caller in byWord[NameOf(piece)])
                {
                    next.Push(caller);
                }
            }
        }

        _leading = leading.ToLookup(NameOf);
    }

    /// <summary>Those that a test reaches.</summary>
    /// <param name="names">Every name that the test, and the shared code it runs in its own file, mention.</param>
    public IReadOnlyList<string> ReachedBy(IReadOnlySet<string> names)
    {
        HashSet<string> seen = [];
        HashSet<string> stops = [];
        Stack<string> next = new(_leading.Count == 0 ? [] : names);

        while (next.TryPop(out string? name))
        {
            if (seen.Add(name))
            {
                foreach (SharedPiece piece in _leading[name])
                {
                    stops.UnionWith(piece.Stops);

                    foreach (string word in piece.Words)
                    {
                        next.Push(Plain(word));
                    }
                }
            }
        }

        return [.. stops];
    }

    private static string NameOf(SharedPiece piece) => piece.RunElsewhereBy ?? piece.Name;

    private static string Plain(string word) => word.TrimStart('.');
}
