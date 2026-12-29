using System.Text.RegularExpressions;

namespace Theseus.Model.Projects;

/// <summary>What the tests of a script share: the hooks of the describe blocks they are in, and the functions they call.</summary>
public sealed partial class ScriptSharedCode
{
    private readonly ScriptCode _source;
    private readonly List<(int Start, SharedPiece Piece)> _hooks;
    private readonly SharedCode _code;

    /// <summary>Reads it.</summary>
    /// <param name="source">The script.</param>
    /// <param name="isInTest">Whether a place is inside a test, whose own code is not shared.</param>
    public ScriptSharedCode(ScriptCode source, Func<int, bool> isInTest)
    {
        ArgumentNullException.ThrowIfNull(source);

        _source = source;
        _hooks = [.. Hook().Matches(source.Shape).Where(match => !isInTest(match.Index))
            .Select(match => (match.Index, PieceAt($"a {match.Groups["name"].Value}", match.Index + match.Length, source.Close(match.Index + match.Length - 1)) with { RunElsewhereBy = null }))];
        _code = new SharedCode([.. _hooks.Select(hook => hook.Piece), .. Function().Matches(source.Shape).Where(match => !isInTest(match.Index))
            .Select(match => PieceAt(match.Groups["name"].Value, match.Index, EndOfFunction(match.Index + match.Length)))]);
    }

    /// <summary>Each part of it by name, once every test has been asked for.</summary>
    public IReadOnlyList<WrittenHelper> Helpers => _code.Helpers;

    /// <summary>The places where it may leave out a test in another file, by the name such a test runs it by.</summary>
    public ILookup<string, string> StopsElsewhere => _code.StopsElsewhere;

    /// <summary>What a test runs of it.</summary>
    /// <param name="from">Where the test starts.</param>
    /// <param name="to">Where it ends.</param>
    /// <param name="groups">Where each describe block starts and ends.</param>
    public SharedReach ReachedBy(int from, int to, IReadOnlyList<(int Start, int End)> groups) => _code.ReachedBy(WordsIn(from, to),
        [.. _hooks.Where(hook => groups.Where(group => group.Start < hook.Start && hook.Start < group.End).All(group => group.Start < from && from < group.End)).Select(hook => hook.Piece)]);

    private SharedPiece PieceAt(string name, int from, int to) => new(name, WordsIn(from, to), new ScriptStops(_source).In(from, to));

    private HashSet<string> WordsIn(int from, int to) => [.. Word().Matches(_source.Shape[from..to]).Select(match => string.Concat(match.Value.Where(letter => !char.IsWhiteSpace(letter))))];

    // A function ends with its braces; one written as an arrow without them ends with its statement.
    private int EndOfFunction(int from)
    {
        int at = from;

        while (at < _source.Shape.Length && _source.Shape[at] is not (';' or '}' or ')' or ']'))
        {
            if (_source.Shape[at] == '{')
            {
                return _source.Close(at);
            }

            at = _source.Shape[at] is '(' or '[' ? _source.Close(at) : at + 1;
        }

        return at;
    }

    [GeneratedRegex(@"(?<![\w.$])(?<name>beforeEach|beforeAll|afterEach|afterAll|before|after)\s*\(")]
    private static partial Regex Hook();

    [GeneratedRegex(@"(?<![\w.$])(?:function\s*\*?\s*(?<name>[\w$]+)|(?:const|let|var)\s+(?<name>[\w$]+)\s*=\s*(?=(?:async\b\s*)?(?:function\b|\(|[\w$]+\s*=>)))")]
    private static partial Regex Function();

    // What is asked of an object, as in page.open(), is not a function of the script.
    [GeneratedRegex(@"(?:(?<!\.\.)\.\s*)?[\w$]+")]
    private static partial Regex Word();
}
