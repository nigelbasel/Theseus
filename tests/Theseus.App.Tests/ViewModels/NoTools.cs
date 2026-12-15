using Theseus.Model.Setup;

namespace Theseus.Tests.ViewModels;

/// <summary>A machine with none of the tools: every run reports the tool was not found.</summary>
public sealed class NoTools : IToolRunner
{
    /// <inheritdoc />
    public ToolRun Run(string program, IReadOnlyList<string> arguments, TimeSpan patience) => new(false, $"{program} was not found");
}
