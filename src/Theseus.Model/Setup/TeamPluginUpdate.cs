using Theseus.Model.Instructions;
using Theseus.Model.Method;
using Theseus.Model.Settings;

namespace Theseus.Model.Setup;

/// <summary>
/// Brings a team's own method plugin to the version the team publishes, once for each version of Theseus. The method Theseus
/// carries needs no update: it arrives with the build.
/// </summary>
/// <param name="settings">Theseus's settings.</param>
/// <param name="theseusVersion">The version of Theseus running.</param>
/// <param name="installed">The plugins installed and switched on.</param>
/// <param name="claude">Runs Claude Code with the arguments given.</param>
public sealed class TeamPluginUpdate(ISettingsStore settings, string theseusVersion, Func<IReadOnlyList<InstalledPlugin>> installed,
    Func<IReadOnlyList<string>, ToolRun> claude)
{
    /// <summary>Whether this version of Theseus has yet to update the team's plugin.</summary>
    public bool IsDue => !new MethodMarketplace(settings.Read()).IsTheseusOwn && settings.Read().TeamPluginUpdatedBy != theseusVersion;

    /// <summary>Updates it when that is due; why it could not, or null. A failure is tried again when Theseus next starts.</summary>
    public string? Run()
    {
        string name = new MethodMarketplace(settings.Read()).Plugin;

        if (!IsDue || installed().FirstOrDefault(each => each.Name == name) is not { } plugin)
        {
            return null;
        }

        string id = plugin.Marketplace.Length == 0 ? name : $"{name}@{plugin.Marketplace}";
        string[] refresh = ["plugin", "marketplace", "update"];
        ToolRun refreshed = claude(plugin.Marketplace.Length == 0 ? refresh : [.. refresh, plugin.Marketplace]);
        ToolRun updated = refreshed.Succeeded ? claude(["plugin", "update", id]) : refreshed;

        if (!updated.Succeeded)
        {
            return $"Your team's method plugin, {name}, could not be updated, so sessions keep the version they have: {updated.Output}";
        }

        settings.Write(settings.Read() with { TeamPluginUpdatedBy = theseusVersion });

        return null;
    }
}
