using Theseus.Model.Settings;

namespace Theseus.Model.Method;

/// <summary>Where the method plugin comes from: a marketplace and the plugin's name in it, as a team sets them.</summary>
public sealed record MethodMarketplace
{
    /// <summary>Theseus's own marketplace, which lists the sample method.</summary>
    public const string TheseusSource = "nigelbasel/Theseus";

    /// <summary>The sample method plugin's name.</summary>
    public const string TheseusPlugin = "agentic-factory";

    /// <summary>The team's marketplace and plugin, each falling back to Theseus's own when left empty.</summary>
    /// <param name="source">What <c>claude plugin marketplace add</c> takes, such as <c>owner/repo</c> or a git URL.</param>
    /// <param name="plugin">The plugin's name, which an installed plugin is known by.</param>
    public MethodMarketplace(string? source, string? plugin)
    {
        Source = string.IsNullOrWhiteSpace(source) ? TheseusSource : source.Trim();
        Plugin = string.IsNullOrWhiteSpace(plugin) ? TheseusPlugin : plugin.Trim();
    }

    /// <summary>The marketplace and plugin the settings name.</summary>
    /// <param name="settings">The settings.</param>
    public MethodMarketplace(TheseusSettings settings)
        : this(settings?.MethodMarketplace, settings?.MethodPlugin)
    {
    }

    /// <summary>What <c>claude plugin marketplace add</c> takes.</summary>
    public string Source { get; }

    /// <summary>The plugin's name, which an installed plugin is known by.</summary>
    public string Plugin { get; }

    /// <summary>Whether this is Theseus's own sample method, which Theseus carries, and not one a team publishes.</summary>
    public bool IsTheseusOwn => string.Equals(Source, TheseusSource, StringComparison.OrdinalIgnoreCase) && Plugin == TheseusPlugin;

    /// <summary>The arguments to Claude Code that add the marketplace, then install the plugin from it, in order.</summary>
    public IReadOnlyList<IReadOnlyList<string>> InstallArguments =>
    [
        ["plugin", "marketplace", "add", Source],
        ["plugin", "install", Plugin],
    ];

    /// <summary>The same commands as a person would type them.</summary>
    public IReadOnlyList<string> InstallCommands => [.. InstallArguments.Select(arguments => "claude " + string.Join(' ', arguments.Select(Quoted)))];

    private static string Quoted(string argument) => argument.Contains(' ', StringComparison.Ordinal) ? $"\"{argument}\"" : argument;
}
