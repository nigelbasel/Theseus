using System.Globalization;

namespace Theseus.Model.Projects;

/// <summary>How many review findings there were of each kind.</summary>
public sealed class FindingCounts
{
    private readonly Dictionary<FindingKind, int> _counts;

    /// <summary>Counts these findings.</summary>
    public FindingCounts(IEnumerable<CheckFinding> findings) =>
        _counts = findings.GroupBy(finding => finding.Kind).ToDictionary(kind => kind.Key, kind => kind.Count());

    /// <summary>How many in all.</summary>
    public int Total => _counts.Values.Sum();

    /// <summary>How many of one kind.</summary>
    public int Of(FindingKind kind) => _counts.GetValueOrDefault(kind);

    /// <summary>"7: correctness 4, tests 3", the most frequent first; "0" with none.</summary>
    public string Words => Total == 0
        ? "0"
        : $"{Number(Total)}: {string.Join(", ", _counts.OrderByDescending(each => each.Value).ThenBy(each => each.Key)
            .Select(each => $"{new FindingKindName(each.Key).Words} {Number(each.Value)}"))}";

    private static string Number(int count) => count.ToString("N0", CultureInfo.InvariantCulture);
}
