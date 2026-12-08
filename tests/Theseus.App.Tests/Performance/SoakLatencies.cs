namespace Theseus.Tests.Performance;

/// <summary>Every latency a soak run measured, by what was measured; safe to add to from any thread.</summary>
internal sealed class SoakLatencies
{
    private readonly Dictionary<string, List<double>> _byName = new(StringComparer.Ordinal);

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
