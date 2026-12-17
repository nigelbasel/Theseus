using Theseus.Model.Attention;
using Theseus.Model.Projects;

namespace Theseus.Model.Reporting.Time;

public sealed class TimeTotals
{
    private const string NoPiece = "";

    private readonly Dictionary<string, TimeSpent> _byCard;
    private readonly Dictionary<string, Dictionary<string, TimeSpent>> _byPiece;

    public TimeTotals(TimeData data, IReadOnlyList<PieceIdEntry> pieces)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(pieces);

        Dictionary<string, PieceIdEntry> byId = pieces.GroupBy(piece => piece.Id, StringComparer.Ordinal)
            .ToDictionary(same => same.Key, same => same.First(), StringComparer.Ordinal);

        _byCard = Sums(data.Facts, fact => fact.Card, data.Breaks);
        _byPiece = data.Facts.Where(fact => fact.Project is not null)
            .GroupBy(fact => fact.Project!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(project => project.Key, project => Sums(project, fact => PieceOf(fact, byId), data.Breaks), StringComparer.OrdinalIgnoreCase);
    }

    public static TimeTotals None { get; } = new(TimeData.Empty, []);

    public TimeSpent ForCard(string key) => _byCard.GetValueOrDefault(key) ?? TimeSpent.None;

    public TimeSpent ForProject(string project) => Sum(PiecesOf(project).Values);

    public TimeSpent ForPiece(string project, string piece) => PiecesOf(project).GetValueOrDefault(piece) ?? TimeSpent.None;

    public TimeSpent NotOnAnyOf(string project, IEnumerable<string> pieces)
    {
        HashSet<string> placed = pieces.ToHashSet(StringComparer.OrdinalIgnoreCase);

        return Sum(PiecesOf(project).Where(piece => !placed.Contains(piece.Key)).Select(piece => piece.Value));
    }

    private Dictionary<string, TimeSpent> PiecesOf(string project) => _byPiece.GetValueOrDefault(project) ?? [];

    // Its id names a piece of the project the time was recorded in; a piece of another project is no piece of this one.
    private static string PieceOf(TimeFact fact, Dictionary<string, PieceIdEntry> byId) =>
        fact.PieceId is { } id && byId.GetValueOrDefault(id) is { } piece && string.Equals(piece.Project, fact.Project, StringComparison.OrdinalIgnoreCase)
            ? piece.Slug
            : NoPiece;

    private static Dictionary<string, TimeSpent> Sums(IEnumerable<TimeFact> facts, Func<TimeFact, string> key, IReadOnlyList<MethodBreak> breaks) =>
        facts.GroupBy(key, StringComparer.OrdinalIgnoreCase).ToDictionary(group => group.Key, group =>
        {
            List<TimeFact> each = [.. group];

            return new TimeSpent(each)
            {
                AttendedIsPartlyMeasured = MethodBreaks.AttendedIsUnmeasured(each.Min(fact => fact.Start), each.Max(fact => fact.End), breaks),
            };
        }, StringComparer.OrdinalIgnoreCase);

    private static TimeSpent Sum(IEnumerable<TimeSpent> parts) => parts.Aggregate(TimeSpent.None, (sum, part) => sum.Plus(part));
}
