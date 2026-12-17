namespace Theseus.Model.Setup;

/// <summary>Runs one of the tools the method needs and waits for it.</summary>
public interface IToolRunner
{
    /// <summary>
    /// Runs <paramref name="program"/> with <paramref name="arguments"/>, each passed as one argument, and waits up to
    /// <paramref name="patience"/>.
    /// </summary>
    /// <param name="program">One of <see cref="ToolsCheck.Claude"/>, <see cref="ToolsCheck.Node"/>, <see cref="ToolsCheck.Git"/>.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="patience">How long it may take.</param>
    ToolRun Run(string program, IReadOnlyList<string> arguments, TimeSpan patience);
}
