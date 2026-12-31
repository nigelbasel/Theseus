namespace Theseus.Model.Instructions;

/// <summary>A plugin that is installed and switched on.</summary>
/// <param name="Name">The plugin's name, which prefixes everything it provides.</param>
/// <param name="InstallPath">Where its files are.</param>
public sealed record InstalledPlugin(string Name, string InstallPath)
{
    /// <summary>The marketplace it was installed from, as Claude Code names it; empty when that is not known.</summary>
    public string Marketplace { get; init; } = string.Empty;
}
