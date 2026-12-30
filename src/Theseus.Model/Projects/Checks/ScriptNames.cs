using System.Text.RegularExpressions;

namespace Theseus.Model.Projects;

/// <summary>The names a script uses round its tests, where a call such as useDocker() sets up every test beside it.</summary>
/// <param name="source">The script.</param>
/// <param name="apart">Where its tests, hooks and functions start and end, whose names are not used round a test.</param>
/// <param name="groups">Where each describe block starts and ends.</param>
public sealed partial class ScriptNames(ScriptCode source, IReadOnlyList<(int Start, int End)> apart, IReadOnlyList<(int Start, int End)> groups)
{
    private readonly Dictionary<string, HashSet<string>> _byBlocks = [];
    private readonly ILookup<string, string> _imported = Import().Matches(source.Shape).SelectMany(match => Renamed().Matches(match.Value))
        .ToLookup(match => match.Groups["here"].Value, match => match.Groups["there"].Value);

    /// <summary>The names used beside a test, in the describe blocks it is in and at the top of the script.</summary>
    /// <param name="at">Where the test starts.</param>
    public IReadOnlySet<string> Round(int at)
    {
        List<(int Start, int End)> others = [.. groups.Where(group => at < group.Start || group.End <= at)];
        string key = string.Join(',', others.Select(group => group.Start));

        if (!_byBlocks.TryGetValue(key, out HashSet<string>? names))
        {
            names = [.. source.NamesOutside([.. apart, .. others, .. Import().Matches(source.Shape).Select(match => (match.Index, match.Index + match.Length))]).Select(name => name.TrimStart('.'))];
            _byBlocks[key] = names;
        }

        return names;
    }

    /// <summary>Names, with what each is called where it was imported from under another.</summary>
    public IReadOnlySet<string> Original(IReadOnlyList<string> names) => names.Concat(names.SelectMany(name => _imported[name])).ToHashSet();

    [GeneratedRegex(@"(?<![\w.$])(?:import\b[^;'""`(]*?\bfrom\b|(?:const|let|var)\s*\{[^}]*\}\s*=\s*(?:await\s+)?(?:require|import)\b)")]
    private static partial Regex Import();

    [GeneratedRegex(@"(?<there>[\w$]+)(?:\s+as\s+|\s*:\s*)(?<here>[\w$]+)")]
    private static partial Regex Renamed();
}
