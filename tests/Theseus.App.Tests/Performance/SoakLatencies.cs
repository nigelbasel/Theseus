namespace Theseus.Tests.Performance;

/// <summary>
/// Every latency a soak run measured, by what was measured, and when each of the slowest ended, so they can be laid
/// beside the machine's own record; safe to add to from any thread.
/// </summary>
internal sealed class SoakLatencies
{
    private const double Outlier = 1000;

    private readonly Dictionary<string, List<double>> _byName = new(StringComparer.Ordinal);
    private readonly List<(DateTime At, string Name, double Milliseconds)> _outliers = [];

    /// <summary>Adds one latency, in milliseconds.</summary>
    public void Add(string name, double milliseconds)
    {
        lock (_byName)
        {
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

    /// <summary>Forgets everything measured so far, giving the slowest of each measure, for a warm-up reported apart.</summary>
    public IReadOnlyList<(string Name, double Milliseconds)> Restart()
    {
        lock (_byName)
        {
            List<(string Name, double Milliseconds)> worst = [.. _byName.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => (pair.Key, pair.Value.Max()))];
            _byName.Clear();
            _outliers.Clear();

            return worst;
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
}
