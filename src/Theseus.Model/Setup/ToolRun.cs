namespace Theseus.Model.Setup;

/// <summary>How a tool's run ended.</summary>
/// <param name="Succeeded">Whether it exited with 0.</param>
/// <param name="Output">What it printed, standard output then standard error, trimmed.</param>
public sealed record ToolRun(bool Succeeded, string Output);
