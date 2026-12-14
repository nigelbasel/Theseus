using System.Diagnostics;
using System.Text.Json;
using Theseus.Tests.Architecture;

namespace Theseus.Tests.Guards;

/// <summary>Runs one of the guard scripts under Node, fed the hook input a session's tool call produces.</summary>
/// <param name="script">The guard's path from the repo root, such as <c>tools/guards/trunk-guard.js</c>.</param>
public sealed class GuardRun(string script)
{
    /// <summary>The decision the guard gave, "deny" or "ask", or null when it let the call through.</summary>
    public string? Decision(string tool, string value, string field = "command", string? cwd = null)
    {
        string? node = FindNode();
        if (node is null)
        {
            Assert.Ignore("Node is not installed here.");
        }

        string path = Path.Combine(new SourceTree().Root, script);
        ProcessStartInfo start = new ProcessStartInfo(node!, $"\"{path}\"")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };

        using Process process = Process.Start(start)!;
        process.StandardInput.Write(JsonSerializer.Serialize(new
        {
            tool_name = tool,
            tool_input = new Dictionary<string, string> { [field] = value },
            cwd = cwd ?? Path.GetTempPath(),
        }));
        process.StandardInput.Close();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(30_000);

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

    private static string? FindNode() =>
        (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator)
            .Select(directory => Path.Combine(directory, "node.exe"))
            .FirstOrDefault(File.Exists);
}
