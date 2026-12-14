using System.Diagnostics;
using Theseus.Model.Diagnostics;
using Theseus.Model.Launching;

namespace Theseus.Model.Setup;

/// <summary>
/// Runs a tool and waits for it: Claude Code found as launches find it, Node and git on the PATH, as Claude Code's hooks
/// and Bash find them.
/// </summary>
/// <param name="claudePath">Claude Code chosen by hand in Options, or empty.</param>
/// <param name="patience">How long a run may take.</param>
public sealed class ToolProcess(string? claudePath, TimeSpan patience)
{
    /// <summary>What <paramref name="program"/> prints for <c>--version</c>, or null when it is not found or does not answer.</summary>
    /// <param name="program">One of <see cref="ToolsCheck.Claude"/>, <see cref="ToolsCheck.Node"/>, <see cref="ToolsCheck.Git"/>.</param>
    public string? VersionOf(string program) => Run(program, ["--version"]) is { Succeeded: true } run ? run.Output : null;

    /// <summary>
    /// Runs <paramref name="program"/> with <paramref name="arguments"/>, each passed as one argument, and waits up to the
    /// patience given.
    /// </summary>
    /// <param name="program">One of <see cref="ToolsCheck.Claude"/>, <see cref="ToolsCheck.Node"/>, <see cref="ToolsCheck.Git"/>.</param>
    /// <param name="arguments">The arguments.</param>
    public ToolRun Run(string program, IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        string? executable = program == ToolsCheck.Claude ? new ClaudeLocator(claudePath).Locate() : OnPath(program + ".exe");

        if (executable is null)
        {
            return new ToolRun(false, $"{program} was not found");
        }

        ProcessStartInfo start = new ProcessStartInfo(executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        try
        {
            using Process? process = Process.Start(start);

            if (process is null)
            {
                return new ToolRun(false, $"{program} could not be started");
            }

            Task<string> output = process.StandardOutput.ReadToEndAsync();
            Task<string> error = process.StandardError.ReadToEndAsync();

            if (!process.WaitForExit(patience))
            {
                process.Kill(entireProcessTree: true);

                return new ToolRun(false, $"{program} did not finish within {patience.TotalSeconds:0} seconds");
            }

            string said = output.Wait(patience) && error.Wait(patience) ? (output.Result + Environment.NewLine + error.Result).Trim() : string.Empty;

            return new ToolRun(process.ExitCode == 0, said);
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            TheseusLog.Debug("{Program} could not be run: {Reason}", program, exception.Message);

            return new ToolRun(false, $"{program} could not be run: {exception.Message}");
        }
    }

    private static string? OnPath(string name)
    {
        foreach (string directory in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
                     .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                string candidate = Path.Combine(directory.Trim(), name);

                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch (ArgumentException)
            {
                // An unusable PATH entry is skipped, as ClaudeLocator skips it.
            }
        }

        return null;
    }
}
