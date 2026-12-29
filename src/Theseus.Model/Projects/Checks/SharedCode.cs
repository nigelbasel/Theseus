namespace Theseus.Model.Projects;

/// <summary>The code that the tests of one file share, and what of it each of them runs. A piece runs another when it mentions its name.</summary>
public sealed class SharedCode(IReadOnlyList<SharedPiece> pieces)
{
    private readonly HashSet<SharedPiece> _reached = new(ReferenceEqualityComparer.Instance);

    /// <summary>Each piece by its name; the ones no test was found to run may be run from another file.</summary>
    public IReadOnlyList<WrittenHelper> Helpers =>
        [.. pieces.GroupBy(piece => piece.Name).Select(named => new WrittenHelper(named.Key, StopsIn(From([.. named])), named.Any(_reached.Contains)))];

    /// <summary>The places where it may leave out a test in another file, by the name such a test runs it by.</summary>
    public ILookup<string, string> StopsElsewhere =>
        pieces.Where(piece => piece.RunElsewhereBy is not null).GroupBy(piece => piece.RunElsewhereBy ?? piece.Name)
            .SelectMany(named => StopsIn(From([.. named])).Select(stop => (Name: named.Key, Stop: stop))).ToLookup(each => each.Name, each => each.Stop);

    /// <summary>The shared code a test runs.</summary>
    /// <param name="words">Every name the test mentions.</param>
    /// <param name="setUps">What is run for it without being called.</param>
    public SharedReach ReachedBy(IReadOnlySet<string> words, IReadOnlyList<SharedPiece> setUps)
    {
        IReadOnlySet<SharedPiece> run = From([.. setUps, .. pieces.Where(piece => words.Contains(piece.Name))]);
        _reached.UnionWith(run);

        return new SharedReach(StopsIn(run), words.Concat(run.SelectMany(piece => piece.Words)).Select(word => word.TrimStart('.')).ToHashSet());
    }

    private HashSet<SharedPiece> From(IReadOnlyList<SharedPiece> start)
    {
        HashSet<SharedPiece> run = new(ReferenceEqualityComparer.Instance);
        Stack<SharedPiece> next = new(start);

        while (next.TryPop(out SharedPiece? piece))
        {
            if (run.Add(piece))
            {
                foreach (SharedPiece called in pieces.Where(each => piece.Words.Contains(each.Name)))
                {
                    next.Push(called);
                }
            }
        }

        return run;
    }

    private static IReadOnlyList<string> StopsIn(IReadOnlySet<SharedPiece> run) => [.. run.SelectMany(piece => piece.Stops).Distinct()];
}
