namespace Theseus.Model.Running;

internal sealed record RunOutput(IEnumerable<string> Lines, DateTimeOffset? LastWrittenUtc);
