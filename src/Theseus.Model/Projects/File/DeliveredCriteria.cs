using System.Globalization;
using System.Text.RegularExpressions;

namespace Theseus.Model.Projects;

public sealed partial class DeliveredCriteria
{
    private const int LongestRange = 100;

    public DeliveredCriteria(string report)
    {
        ArgumentNullException.ThrowIfNull(report);

        string? named = Statement(report);
        IReadOnlyList<Match> matches = named is null ? [] : [.. Named().Matches(named).Cast<Match>()];
        Criteria = matches.All(IsReadable) ? [.. matches.SelectMany(Each).Distinct()] : [];
        IsUnreadable = Criteria.Count == 0 && named?.StartsWith("none", StringComparison.OrdinalIgnoreCase) != true;
    }

    public IReadOnlyList<DeliveredCriterion> Criteria { get; }

    public bool IsUnreadable { get; }

    private static string? Statement(string report)
    {
        List<string> lines = Unfenced(report);
        int at = lines.FindIndex(line => Opening().IsMatch(line));

        if (at < 0)
        {
            return null;
        }

        string statement = Opening().Match(lines[at]).Groups["rest"].Value.Trim();
        bool hasItsOwnBlock = statement.Length == 0;

        foreach (string line in lines.Skip(at + 1))
        {
            bool isBlank = line.Trim().Length == 0;

            if (isBlank && hasItsOwnBlock && statement.Length == 0)
            {
                continue;
            }

            if (isBlank || line.TrimStart().StartsWith('#') || (!hasItsOwnBlock && !statement.EndsWith(',')))
            {
                break;
            }

            statement = $"{statement}, {line.Trim().TrimStart('-', '*', ' ')}".TrimStart(',', ' ');
        }

        return statement;
    }

    private static List<string> Unfenced(string report)
    {
        List<string> lines = [];
        bool fenced = false;

        foreach (string line in report.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                fenced = !fenced;
            }
            else if (!fenced)
            {
                lines.Add(line);
            }
        }

        return lines;
    }

    private static bool IsReadable(Match match) => Last(match) - Number(match, "first") is >= 0 and < LongestRange;

    private static IEnumerable<DeliveredCriterion> Each(Match match)
    {
        string objective = match.Groups["objective"].Value;
        int first = Number(match, "first");

        return Enumerable.Range(first, Last(match) - first + 1).Select(place => new DeliveredCriterion(objective, place));
    }

    private static int Last(Match match) => Number(match, match.Groups["last"].Success ? "last" : "first");

    private static int Number(Match match, string group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^[\s>#*_-]*Delivers(?:[*_]*\s*:[*_]*(?<rest>.*)|(?<=#+\s+[*_]*Delivers)[*_]*(?<rest>)\s*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Opening();

    [GeneratedRegex(@"(?<![\d.])(?<objective>\d+\.\d+)\.(?<first>\d{1,4})(?!\d|\.\d)(?:(?:[-\u2013]|\s*(?:[-\u2013]|\bto\b)\s*\k<objective>\.)(?<last>\d{1,4})(?!\w|\.\d))?")]
    private static partial Regex Named();
}
