using System.Diagnostics;
using System.Text.Json;
using Theseus.Tests.Plugin;

namespace Theseus.Tests.Guards;

/// <summary>Runs one of the guard scripts under Node, fed the hook input a session's tool call produces.</summary>
/// <param name="script">The guard's path from the repo root, such as <c>tools/guards/trunk-guard.js</c>.</param>
public sealed class GuardRun(string script)
{
    /// <summary>The decision the guard gave, "deny" or "ask", or null when it let the call through.</summary>
    public string? Decision(string tool, string value, string field = "command", string? cwd = null)
    {
        string output = PluginScript.Run(script, JsonSerializer.Serialize(new
        {
            tool_name = tool,
            tool_input = new Dictionary<string, string> { [field] = value },
            cwd = cwd ?? Path.GetTempPath(),
        }));

        if (output.Length == 0)
        {
            return null;
        }

        using JsonDocument decision = JsonDocument.Parse(output);
        return decision.RootElement.GetProperty("hookSpecificOutput").GetProperty("permissionDecision").GetString();
    }

    /// <summary>Runs git in a folder and waits for it.</summary>
    public static void Git(string folder, params string[] arguments)
    {
        ProcessStartInfo start = new ProcessStartInfo("git") { WorkingDirectory = folder, UseShellExecute = false };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start)!;
        process.WaitForExit(30_000);
    }
}
