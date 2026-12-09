using System.Globalization;

namespace Theseus.Model.Mcp;

/// <summary>
/// How long the server's tool and lock calls took since the last summary: how many of each, and the slowest. The load
/// log writes one summary per sample, so a recorded day shows every call's budget without a line per call.
/// </summary>
public sealed class CallTimes
{
    private readonly Lock _gate = new();
    private Dictionary<string, (int Count, TimeSpan Slowest)> _calls = new(StringComparer.Ordinal);

    /// <summary>Counts one call of <paramref name="name"/>.</summary>
    public void Record(string name, TimeSpan took)
    {
        lock (_gate)
        {
            (int count, TimeSpan slowest) = _calls.GetValueOrDefault(name);
            _calls[name] = (count + 1, took > slowest ? took : slowest);
        }
    }

    /// <summary>
    /// The calls since the last summary, for example "calls: lock check 120, slowest 14 ms; tool whoami 40, slowest
    /// 82 ms", and starts counting again; null when there were none.
    /// </summary>
    public string? Summary()
    {
        Dictionary<string, (int Count, TimeSpan Slowest)> calls;

        lock (_gate)
        {
            calls = _calls;
            _calls = new Dictionary<string, (int Count, TimeSpan Slowest)>(StringComparer.Ordinal);
        }

        return calls.Count == 0
            ? null
            : "calls: " + string.Join("; ", calls.OrderBy(each => each.Key, StringComparer.Ordinal).Select(each =>
                string.Create(CultureInfo.InvariantCulture, $"{each.Key} {each.Value.Count}, slowest {each.Value.Slowest.TotalMilliseconds:0} ms")));
    }
}
