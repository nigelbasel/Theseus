namespace Theseus.Tests.Performance;

/// <summary>
/// Every latency a soak run measured, by what was measured, and when each of the slowest ended, so they can be laid
/// beside the machine's own record; safe to add to from any thread.
/// </summary>
internal sealed class SoakLatencies
{
    private const double Outlier = 1000;

    private readonly Dictionary<string, List<double>> _byName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _warming = new(StringComparer.Ordinal);
    private DateTime _countFrom = DateTime.MinValue;
    private readonly List<(DateTime At, string Name, double Milliseconds)> _outliers = [];

    /// <summary>Adds one latency, in milliseconds, that has just ended.</summary>
    public void Add(string name, double milliseconds)
    {
        DateTime ended = DateTime.Now;

        lock (_byName)
        {
            if (ended.AddMilliseconds(-milliseconds) < _countFrom)
            {
                Warming(name, milliseconds);

                return;
            }

            if (!_byName.TryGetValue(name, out List<double>? list))
            {
                list = [];
                _byName[name] = list;
            }

            list.Add(milliseconds);

            if (milliseconds >= Outlier)
            {
                _outliers.Add((DateTime.Now, name, milliseconds));
            }
        }
    }

    /// <summary>
    /// Sets apart everything measured so far, and anything measured later that began before now, as the warm-up.
    /// </summary>
    public void CountFromNow()
    {
        lock (_byName)
        {
            foreach ((string name, List<double> milliseconds) in _byName)
            {
                Warming(name, milliseconds.Max());
            }

            _byName.Clear();
            _outliers.Clear();
            _countFrom = DateTime.Now;
        }
    }

    /// <summary>The slowest of each measure in the warm-up.</summary>
    public IReadOnlyList<(string Name, double Milliseconds)> WarmUp()
    {
        lock (_byName)
        {
            return [.. _warming.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => (pair.Key, pair.Value))];
        }
    }

    /// <summary>Every latency of a second or more, with the local time it ended, slowest first.</summary>
    public IReadOnlyList<(DateTime At, string Name, double Milliseconds)> Outliers()
    {
        lock (_byName)
        {
            return [.. _outliers.OrderByDescending(each => each.Milliseconds)];
        }
    }

    /// <summary>The latencies of every name that starts with <paramref name="prefix"/>, together.</summary>
    public IReadOnlyList<double> Of(string prefix)
    {
        lock (_byName)
        {
            return [.. _byName.Where(pair => pair.Key.StartsWith(prefix, StringComparison.Ordinal)).SelectMany(pair => pair.Value)];
        }
    }

    /// <summary>Each name and its latencies.</summary>
    public IReadOnlyList<(string Name, IReadOnlyList<double> Milliseconds)> All()
    {
        lock (_byName)
        {
            return [.. _byName.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => (pair.Key, (IReadOnlyList<double>)[.. pair.Value]))];
        }
    }

    private void Warming(string name, double milliseconds) =>
        _warming[name] = Math.Max(milliseconds, _warming.GetValueOrDefault(name));
}
