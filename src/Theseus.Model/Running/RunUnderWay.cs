namespace Theseus.Model.Running;

public sealed record RunUnderWay(HeadlessRunStart Start, DateTimeOffset StartedUtc, int ProcessId, string? ProcessStart);
