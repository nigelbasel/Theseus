using System.Diagnostics;
using System.Text.Json;

namespace Theseus.Model.Guards;

/// <summary>
/// Whether an installed guard that reads shell commands works: run as the hook runs it, in a fixture folder made for the
/// check, it must refuse one command and pass another. Never runs either command.
/// </summary>
public static class CommandGuardProof
{
    /// <summary>Runs the guard at a path on a check.</summary>
    /// <param name="guardPath">The installed guard.</param>
    /// <param name="check">What it must refuse and pass.</param>
    /// <param name="timeout">How long each run may take; null for a minute, which a loaded machine needs to start Node and git.</param>
    public static GuardOutcome Run(string guardPath, CommandGuardCheck check, TimeSpan? timeout = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(guardPath);
        ArgumentNullException.ThrowIfNull(check);

        try
        {
            List<string> errors = [];

            return WithErrors(Check(guardPath, check, timeout ?? TimeSpan.FromMinutes(1), errors), errors);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException
                                          or System.ComponentModel.Win32Exception)
        {
            return new GuardOutcome(false, $"Could not run the check: {exception.Message}");
        }
    }

    private static GuardOutcome Check(string guardPath, CommandGuardCheck check, TimeSpan timeout, List<string> errors)
    {
        if (HoldoutGuardProof.FindNode() is not { } node)
        {
            return new GuardOutcome(false, "Node is not on the PATH, so the hook cannot run the guard.");
        }

        string fixture = Path.Combine(Path.GetTempPath(), "theseus-guard-check", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(fixture);

        try
        {
            if (check.Fixture is { } script && !Made(node, script, fixture, timeout, errors))
            {
                return new GuardOutcome(false, "Could not make the fixture folder the check runs in.");
            }

            string? refused = Decision(node, guardPath, fixture, check.Refused, check.Environment, timeout, errors);
            if (refused is null)
            {
                return NoAnswer(timeout);
            }

            if (refused != check.RefusedAs)
            {
                return new GuardOutcome(false, $"Checked on a fixture folder: the installed guard did not refuse {check.RefusedSaid}, so it protects nothing.");
            }

            string? passed = Decision(node, guardPath, fixture, check.Passed, check.Environment, timeout, errors);
            if (passed is null)
            {
                return NoAnswer(timeout);
            }

            if (passed != "allow")
            {
                return new GuardOutcome(false, $"Checked on a fixture folder: the installed guard did not pass {check.PassedSaid}, so it would stop ordinary work.");
            }

            return new GuardOutcome(true, $"Checked on a fixture folder: it refused {check.RefusedSaid} and passed {check.PassedSaid}.");
        }
        finally
        {
            try
            {
                // Git makes the files of its objects read-only, and a read-only file is not deleted.
                foreach (string file in Directory.EnumerateFiles(fixture, "*", SearchOption.AllDirectories))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }

                Directory.Delete(fixture, recursive: true);
            }
            catch (Exception held) when (held is IOException or UnauthorizedAccessException)
            {
                // A fixture left in the temp folder harms nothing.
            }
        }
    }

    private static GuardOutcome NoAnswer(TimeSpan timeout) =>
        new(false, $"Checked on a fixture folder: the installed guard did not answer within {timeout.TotalSeconds:0} seconds.");

    // Runs the fixture script given on Node's standard input, in the fixture folder; whether it finished without error.
    private static bool Made(string node, string script, string fixture, TimeSpan timeout, List<string> errors) =>
        Node(node, "-", fixture, script, new Dictionary<string, string>(), timeout, errors) is { ExitCode: 0 };

    // What the guard decided for a Bash call of the command: deny, ask, or allow when it said neither; null when it did
    // not answer in time.
    private static string? Decision(string node, string guardPath, string fixture, string command,
        IReadOnlyDictionary<string, string> environment, TimeSpan timeout, List<string> errors)
    {
        string input = JsonSerializer.Serialize(new
        {
            cwd = fixture,
            tool_name = "Bash",
            tool_input = new { command },
        });

        return Node(node, guardPath, fixture, input, environment, timeout, errors) is { } ran ? new GuardVerdict(ran.Output).Decision : null;
    }

    // Runs Node on a script, or on its standard input for "-", in the fixture folder; null when it did not finish in time.
    private static (int ExitCode, string Output)? Node(string node, string script, string fixture, string input,
        IReadOnlyDictionary<string, string> environment, TimeSpan timeout, List<string> errors)
    {
        ProcessStartInfo start = new ProcessStartInfo(node)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = fixture,
        };
        start.ArgumentList.Add(script);

        foreach ((string? name, string? value) in environment)
        {
            start.Environment[name] = value;
        }

        using Process process = Process.Start(start) ?? throw new InvalidOperationException("Node did not start.");
        process.StandardInput.Write(input);
        process.StandardInput.Close();
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit(timeout))
        {
            process.Kill(entireProcessTree: true);

            return null;
        }

        errors.Add(error.Result);

        return (process.ExitCode, output.Result);
    }

    // What a guard wrote to its error output is said with the outcome, which Options shows and logs.
    private static GuardOutcome WithErrors(GuardOutcome outcome, List<string> errors)
    {
        string said = string.Join(" ", errors.Select(error => error.Trim()).Where(error => error.Length > 0));

        return said.Length == 0 ? outcome : outcome with { Message = $"{outcome.Message} The guard wrote to its error output: {said}" };
    }
}
