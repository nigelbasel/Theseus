namespace Theseus.Model.Setup;

/// <summary>What a tool prints for <c>--version</c> on this machine, for <see cref="ToolsCheck"/>.</summary>
/// <param name="tools">Runs the tool.</param>
public sealed class ToolVersion(IToolRunner tools)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <summary>The version output of <paramref name="program"/>, or null when it is not found or does not answer.</summary>
    /// <param name="program">One of <see cref="ToolsCheck.Claude"/>, <see cref="ToolsCheck.Node"/>, <see cref="ToolsCheck.Git"/>.</param>
    public string? Of(string program) => tools.Run(program, ["--version"], Patience) is { Succeeded: true } run ? run.Output : null;
}
