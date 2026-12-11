namespace Theseus.Model.Diagnostics;

public sealed record StartupTimes(DateTimeOffset StartedUtc, IReadOnlyDictionary<string, TimeSpan> Steps);
