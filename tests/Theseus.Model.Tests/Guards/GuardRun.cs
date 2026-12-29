using System.Diagnostics;
using System.Text.Json;
using Theseus.Tests.Plugin;

namespace Theseus.Tests.Guards;

/// <summary>Runs one of the guard scripts under Node, fed the hook input a session's tool call produces.</summary>
/// <param name="script">The guard's path from the repo root, such as <c>tools/guards/trunk-guard.js</c>.</param>
/// <param name="gitBudget">
/// How long the trunk guard may wait for git in all: two minutes unless given, so a loaded machine running the suite cannot turn
/// its answer into "ask".
/// </param>
public sealed class GuardRun(string script, TimeSpan? gitBudget = null)
{
    private static readonly TimeSpan GitPatience = TimeSpan.FromMinutes(5);

    /// <summary>The decision the guard gave, "deny" or "ask", or null when it let the call through.</summary>
    public string? Decision(string tool, string value, string field = "command", string? cwd = null) =>
        Said(tool, value, field, cwd, "permissionDecision");

    /// <summary>Why the guard decided as it did, or null when it let the call through.</summary>
    public string? Reason(string tool, string value, string field = "command", string? cwd = null) =>
        Said(tool, value, field, cwd, "permissionDecisionReason");

    private string? Said(string tool, string value, string field, string? cwd, string property)
    {
        string output = PluginScript.Run(script, JsonSerializer.Serialize(new
        {
            tool_name = tool,
            tool_input = new Dictionary<string, string> { [field] = value },
            cwd = cwd ?? Path.GetTempPath(),
        }), environment: new Dictionary<string, string>
        {
            ["TRUNK_GUARD_GIT_BUDGET_MS"] = ((int)(gitBudget ?? TimeSpan.FromMinutes(2)).TotalMilliseconds).ToString(System.Globalization.CultureInfo.InvariantCulture),
        });

        if (output.Length == 0)
        {
            return null;
        }

        using JsonDocument decision = JsonDocument.Parse(output);
        return decision.RootElement.GetProperty("hookSpecificOutput").GetProperty(property).GetString();
    }

    /// <summary>Runs git in a folder until it ends, however long a loaded machine makes it take, and fails the test when git fails.</summary>
    public static void Git(string folder, params string[] arguments)
    {
        ProcessStartInfo start = new ProcessStartInfo("git") { WorkingDirectory = folder, UseShellExecute = false, RedirectStandardError = true };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start)!;
        Task<string> errors = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit(GitPatience))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            Assert.Fail($"git {string.Join(' ', arguments)} did not end within {GitPatience.TotalMinutes:0} minutes.");
        }

        process.WaitForExit();
        Assert.That(process.ExitCode, Is.Zero, $"git {string.Join(' ', arguments)} failed: {errors.Result}");
    }
}
