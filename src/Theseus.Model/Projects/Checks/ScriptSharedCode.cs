using System.Text.RegularExpressions;

namespace Theseus.Model.Projects;

/// <summary>What the tests of a script share: the hooks of the describe blocks they are in, and the functions they call.</summary>
public sealed partial class ScriptSharedCode
{
    private const string EveryScript = "a hook of a file with no test";

    private readonly ScriptCode _source;
    private readonly List<(int Start, SharedPiece Piece)> _hooks;
    private readonly SharedCode _code;
    private readonly ScriptNames _names;

    /// <summary>Reads it.</summary>
    /// <param name="source">The script.</param>
    /// <param name="tests">Where each test starts and ends, whose own code is not shared.</param>
    /// <param name="groups">Where each describe block starts and ends.</param>
    public ScriptSharedCode(ScriptCode source, IReadOnlyList<(int Start, int End)> tests, IReadOnlyList<(int Start, int End)> groups)
    {
        ArgumentNullException.ThrowIfNull(source);

        _source = source;
        List<Match> hooks = [.. Hook().Matches(source.Shape).Where(match => !IsIn(tests, match.Index))];
        List<(string Name, int Start, int End)> functions = [.. Function().Matches(source.Shape).Where(match => !IsIn(tests, match.Index))
            .Select(match => (match.Groups["name"].Value, match.Index, EndOfFunction(match.Index + match.Length)))];
        List<(int Start, int End)> bodies = [.. functions.Select(function => (function.Start, function.End))];

        // A hook in a file with no test, such as a set-up file, runs for the tests of every other.
        _hooks = [.. hooks.Select(match => (match.Index, PieceAt($"a {match.Groups["name"].Value}", match.Index + match.Length, source.Close(match.Index + match.Length - 1))
            with { RunElsewhereBy = tests.Count == 0 && !IsIn(bodies, match.Index) ? EveryScript : null }))];
        Pieces = [.. _hooks.Select(hook => hook.Piece), .. functions.Select(function => PieceAt(function.Name, function.Start, function.End))];
        _code = new SharedCode(Pieces);
        _names = new ScriptNames(source, [.. tests, .. bodies, .. hooks.Select(match => (match.Index, source.Close(match.Index + match.Length - 1)))], groups);
    }

    /// <summary>Each part of it by name, once every test has been asked for.</summary>
    public IReadOnlyList<WrittenHelper> Helpers => _code.Helpers;

    /// <summary>Each piece of it.</summary>
    public IReadOnlyList<SharedPiece> Pieces { get; }

    /// <summary>What a test runs of it.</summary>
    /// <param name="from">Where the test starts.</param>
    /// <param name="to">Where it ends.</param>
    /// <param name="groups">Where each describe block starts and ends.</param>
    public SharedReach ReachedBy(int from, int to, IReadOnlyList<(int Start, int End)> groups)
    {
        SharedReach reach = _code.ReachedBy(WordsIn(from, to),
            [.. _hooks.Where(hook => groups.Where(group => group.Start < hook.Start && hook.Start < group.End).All(group => group.Start < from && from < group.End)).Select(hook => hook.Piece)]);

        return reach with { Names = _names.Original([.. reach.Names, .. _names.Round(from), EveryScript]) };
    }

    private static bool IsIn(IReadOnlyList<(int Start, int End)> parts, int at) => parts.Any(part => part.Start <= at && at < part.End);

    private SharedPiece PieceAt(string name, int from, int to) => new(name, WordsIn(from, to), new ScriptStops(_source).In(from, to));

    private HashSet<string> WordsIn(int from, int to) => [.. _source.NamesOutside([(0, from), (to, _source.Shape.Length)])];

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
}
