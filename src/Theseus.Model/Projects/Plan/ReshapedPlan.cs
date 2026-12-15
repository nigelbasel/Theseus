using System.Globalization;

namespace Theseus.Model.Projects;

/// <summary>
/// A plan being reshaped: objectives taken out of their phase and put into another place, the rest of each phase
/// renumbered around them, and every reference Theseus writes to a renumbered objective moved with it. An objective taken
/// out closes its gap; one put in opens a place; gaps the plan already had are kept.
/// </summary>
public sealed class ReshapedPlan
{
    private readonly IReadOnlyList<PlanSection> _sections;
    private readonly Dictionary<int, List<Objective>> _phases;
    private readonly Dictionary<string, (int Phase, int Minor)> _places;
    private readonly Dictionary<string, string> _numbersBefore;
    private readonly Dictionary<string, string> _mergedInto = new(StringComparer.Ordinal);

    /// <summary>Starts from the plan as it is.</summary>
    public ReshapedPlan(IReadOnlyList<PlanSection> sections)
    {
        ArgumentNullException.ThrowIfNull(sections);

        _sections = sections;
        List<Phase> phases = [.. sections.OfType<Phase>()];
        _phases = phases.ToDictionary(phase => phase.Number, phase => phase.Objectives.ToList());
        _places = phases.SelectMany(phase => phase.Objectives.Select(objective => (objective.Id, Place: (phase.Number, objective.Minor))))
            .ToDictionary(each => each.Id, each => each.Place, StringComparer.Ordinal);
        _numbersBefore = phases.SelectMany(phase => phase.Objectives)
            .ToDictionary(objective => objective.Id, objective => objective.Number, StringComparer.Ordinal);
    }

    /// <summary>The objectives of a phase, in their order now.</summary>
    public IReadOnlyList<Objective> In(int phase) => _phases[phase];

    /// <summary>Takes an objective out of its phase; those after it move up one.</summary>
    public void Take(Objective objective)
    {
        ArgumentNullException.ThrowIfNull(objective);

        (int phase, int minor) = _places[objective.Id];
        _phases[phase].RemoveAll(each => each.Id == objective.Id);
        _places.Remove(objective.Id);
        Shift(phase, minor + 1, -1);
    }

    /// <summary>Puts an objective into a phase at a place in its order, from 0; those from that place move down one.</summary>
    public void Put(Objective objective, int phase, int index)
    {
        ArgumentNullException.ThrowIfNull(objective);

        List<Objective> objectives = _phases[phase];
        int minor = index == 0 ? 1 : _places[objectives[index - 1].Id].Minor + 1;
        Shift(phase, minor, 1);
        objectives.Insert(index, objective);
        _places[objective.Id] = (phase, minor);
    }

    /// <summary>Replaces an objective with a changed copy of it, in the same place.</summary>
    public void Replace(Objective objective)
    {
        ArgumentNullException.ThrowIfNull(objective);

        List<Objective> objectives = _phases[_places[objective.Id].Phase];
        objectives[objectives.FindIndex(each => each.Id == objective.Id)] = objective;
    }

    /// <summary>Says a taken objective went into another, so references to it follow that one.</summary>
    public void Merged(Objective gone, Objective into)
    {
        ArgumentNullException.ThrowIfNull(gone);
        ArgumentNullException.ThrowIfNull(into);

        _mergedInto[gone.Number] = into.Id;
    }

    /// <summary>The number an objective has now.</summary>
    public string NumberOf(Objective objective)
    {
        ArgumentNullException.ThrowIfNull(objective);

        (int phase, int minor) = _places[objective.Id];

        return string.Create(CultureInfo.InvariantCulture, $"{phase}.{minor}");
    }

    /// <summary>"4.2 to 4.3, 4.3 to 4.4" for every objective still there whose number changed; empty when none did.</summary>
    public string Renumbered => new ObjectiveMoves(Moves(includeMerged: false)).Described;

    /// <summary>The plan's sections as reshaped, with the references moved.</summary>
    public IReadOnlyList<PlanSection> Sections
    {
        get
        {
            ObjectiveMoves moves = new(Moves(includeMerged: true));

            return [.. _sections.Select(section => section is Phase phase ? phase with { Objectives = [.. _phases[phase.Number]] } : section)
                .Select(moves.In)];
        }
    }

    private Dictionary<string, string> Moves(bool includeMerged)
    {
        Dictionary<string, string> moves = _places.Keys
            .Select(id => (Before: _numbersBefore[id], After: NumberOf(id)))
            .Where(each => each.Before != each.After)
            .OrderBy(each => each.Before, Comparer<string>.Create(CompareNumbers))
            .ToDictionary(each => each.Before, each => each.After, StringComparer.Ordinal);

        if (includeMerged)
        {
            foreach ((string gone, string into) in _mergedInto)
            {
                moves[gone] = NumberOf(into);
            }
        }

        return moves;
    }

    private string NumberOf(string id) => string.Create(CultureInfo.InvariantCulture, $"{_places[id].Phase}.{_places[id].Minor}");

    private void Shift(int phase, int from, int by)
    {
        foreach (Objective objective in _phases[phase].Where(each => _places[each.Id].Minor >= from))
        {
            _places[objective.Id] = (phase, _places[objective.Id].Minor + by);
        }
    }

    private static int CompareNumbers(string one, string other)
    {
        static (int Major, int Minor) Parts(string number)
        {
            string[] parts = number.Split('.');

            return (int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture));
        }

        return Parts(one).CompareTo(Parts(other));
    }
}
