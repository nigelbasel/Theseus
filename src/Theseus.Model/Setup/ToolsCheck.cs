using System.Text.RegularExpressions;
using Theseus.Model.Instructions;

namespace Theseus.Model.Setup;

/// <summary>
/// The setup's tools step: Claude Code at the minimum Getting started names, Node and git found, and the method plugin
/// installed. It only reports; the setup offers to install the plugin with <see cref="PluginInstall"/>.
/// </summary>
public sealed partial class ToolsCheck
{
    /// <summary>Asked of the version reader for Claude Code.</summary>
    public const string Claude = "claude";

    /// <summary>Asked of the version reader for Node.</summary>
    public const string Node = "node";

    /// <summary>Asked of the version reader for git.</summary>
    public const string Git = "git";

    /// <summary>The oldest Claude Code that refuses a tool call when a guard cannot run (getting-started.md, section 1).</summary>
    public static Version ClaudeMinimum { get; } = new(2, 1, 295);

    private readonly Func<string, string?> _versionOf;
    private readonly Func<IReadOnlyList<InstalledPlugin>> _installed;
    private readonly string _plugin;
    private readonly bool _isCarried;

    /// <summary>Creates the check.</summary>
    /// <param name="versionOf">What a tool prints for <c>--version</c>, or null when it is not found.</param>
    /// <param name="installed">The plugins installed and switched on.</param>
    /// <param name="plugin">The method plugin's name.</param>
    /// <param name="isCarried">Whether Theseus carries that plugin and gives it to its sessions itself.</param>
    public ToolsCheck(Func<string, string?> versionOf, Func<IReadOnlyList<InstalledPlugin>> installed, string plugin, bool isCarried = false)
    {
        _isCarried = isCarried;
        _plugin = plugin;
        _versionOf = versionOf;
        _installed = installed;
    }

    /// <summary>One finding per tool, in the order Getting started lists them.</summary>
    public IReadOnlyList<ToolFinding> Run() =>
    [
        ClaudeFinding(_versionOf(Claude)),
        Found("Node", _versionOf(Node), "Node was not found on the PATH: without it every tool call is refused"),
        Found("git", _versionOf(Git), "git was not found on the PATH"),
        _isCarried ? new ToolFinding(PluginFinding, true, $"The {_plugin} plugin comes with Theseus: every session it starts gets it")
            : _installed().Any(each => each.Name == _plugin)
            ? new ToolFinding(PluginFinding, true, $"The {_plugin} plugin is installed")
            : new ToolFinding(PluginFinding, false, $"The {_plugin} plugin is not installed"),
    ];

    private string PluginFinding => $"{_plugin} plugin";

    private static ToolFinding ClaudeFinding(string? output)
    {
        if (output is null)
        {
            return new ToolFinding("Claude Code", false, "Claude Code was not found");
        }

        if (VersionText().Match(output) is not { Success: true } match || !Version.TryParse(match.Value, out Version? version))
        {
            return new ToolFinding("Claude Code", false, $"Claude Code's version could not be read; {ClaudeMinimum} or later is needed");
        }

        return version >= ClaudeMinimum
            ? new ToolFinding("Claude Code", true, $"Claude Code {version}")
            : new ToolFinding("Claude Code", false, $"Claude Code {version} is older than {ClaudeMinimum}: run claude update");
    }

    private static ToolFinding Found(string name, string? output, string missing) =>
        output is null
            ? new ToolFinding(name, false, missing)
            : new ToolFinding(name, true, $"{name} {VersionText().Match(output).Value}".TrimEnd());

    [GeneratedRegex(@"\d+(\.\d+){1,3}")]
    private static partial Regex VersionText();
}
