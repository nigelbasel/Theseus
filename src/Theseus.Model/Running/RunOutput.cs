namespace Theseus.Model.Running;

public sealed record RunOutput(IEnumerable<string> Lines, DateTimeOffset? LastWrittenUtc);
