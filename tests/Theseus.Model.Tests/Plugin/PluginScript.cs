using System.Diagnostics;
using Theseus.Tests.Architecture;

namespace Theseus.Tests.Plugin;

/// <summary>The plugin's files, read and run from the repo as an installed plugin would.</summary>
public static class PluginScript
{
    /// <summary>What a Node script prints, given its input and argument; the test is ignored where Node is missing.</summary>
    public static string Run(string script, string input, string argument = "")
    {
        string? node = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator)
            .Select(directory => Path.Combine(directory, "node.exe"))
            .FirstOrDefault(File.Exists);
        if (node is null)
        {
            Assert.Ignore("Node is not installed here.");
        }

        ProcessStartInfo start = new ProcessStartInfo(node!, $"\"{Full(script)}\" {argument}".TrimEnd())
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };

        using Process process = Process.Start(start)!;
        process.StandardInput.Write(input);
        process.StandardInput.Close();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(30_000);
        return output;
    }

    /// <summary>A repo-relative path made absolute.</summary>
    public static string Full(string relative) => Path.GetFullPath(Path.Combine(new SourceTree().Root, relative));
}
