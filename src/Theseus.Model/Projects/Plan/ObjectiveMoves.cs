using System.Globalization;
using System.Text.RegularExpressions;

namespace Theseus.Model.Projects;

/// <summary>
/// The objectives whose numbers change, and the references to their numbers that move with them.
/// </summary>
public sealed partial class ObjectiveMoves
{
    private readonly Dictionary<string, string> _moves;

    /// <summary>Moves every objective of a phase numbered after <paramref name="after"/>.</summary>
    public ObjectiveMoves(Phase phase, int after)
    {
        ArgumentNullException.ThrowIfNull(phase);

        _moves = phase.Objectives.Select(objective => (objective.Number, objective.Minor))
            .Where(objective => objective.Minor > after)
            .OrderBy(objective => objective.Minor)
            .ToDictionary(objective => objective.Number,
                objective => string.Create(CultureInfo.InvariantCulture, $"{phase.Number}.{objective.Minor + 1}"), StringComparer.Ordinal);
    }

    /// <summary>Moves each objective numbered as a key to the number beside it.</summary>
    public ObjectiveMoves(IReadOnlyDictionary<string, string> moves)
    {
        ArgumentNullException.ThrowIfNull(moves);

        _moves = new Dictionary<string, string>(moves, StringComparer.Ordinal);
    }

    /// <summary>"4.2 to 4.3, 4.3 to 4.4", or empty when nothing moves.</summary>
    public string Described => string.Join(", ", _moves.Select(move => $"{move.Key} to {move.Value}"));

    /// <summary>The text with each moved number replaced.</summary>
    public string In(string text) => Reference().Replace(text, match => _moves.GetValueOrDefault(match.Value) ?? match.Value);

    /// <summary>The section with every objective moved, and the references in the text Theseus writes.</summary>
    public PlanSection In(PlanSection section) => section switch
    {
        Phase phase => phase with { Objectives = [.. phase.Objectives.Select(In)] },
        Rounds rounds => rounds with
        {
            All = [.. rounds.All.Select(round => round with { Name = In(round.Name), Why = In(round.Why), By = In(round.By) })],
        },
        _ => section,
    };

    private Objective In(Objective objective) => objective with
    {
        Number = _moves.GetValueOrDefault(objective.Number) ?? objective.Number,
        Criteria = [.. objective.Criteria.Select(criterion => criterion with
        {
            Waiting = criterion.Waiting is { } waiting ? In(waiting) : null,
            Evidence = criterion.Evidence is { } evidence ? In(evidence) : null,
        })],
    };

    [GeneratedRegex(@"(?<![\d.])\d+\.\d+(?!\d|\.\d)")]
    private static partial Regex Reference();
}
