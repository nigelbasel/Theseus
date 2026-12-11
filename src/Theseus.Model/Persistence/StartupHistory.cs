using Theseus.Model.Diagnostics;

namespace Theseus.Model.Persistence;

public sealed class StartupHistory(JsonLinesLog<StartupTimes> log)
{
    private const int StartsCounted = 10;

    public void Add(StartupTimes start) => log.Append(start);

    public IReadOnlyDictionary<string, TimeSpan> Usual() => log.Read()
        .Where(start => start.Steps is not null)
        .TakeLast(StartsCounted)
        .SelectMany(start => start.Steps)
        .GroupBy(step => step.Key, step => step.Value, StringComparer.Ordinal)
        .ToDictionary(step => step.Key, step => step.Order().ElementAt(step.Count() / 2), StringComparer.Ordinal);
}
