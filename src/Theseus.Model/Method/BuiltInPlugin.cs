namespace Theseus.Model.Method;

/// <summary>
/// The method plugin installed beside Theseus, the version its build was made with. Theseus gives its folder to each session
/// it starts, so nothing is installed into Claude Code; a team that publishes its own method uses that instead.
/// </summary>
/// <param name="installFolder">The folder it is in: Theseus's own, or the copy its sessions run from, which an update leaves in place.</param>
/// <param name="exists">Whether a file exists.</param>
public sealed class BuiltInPlugin(string installFolder, Func<string, bool> exists)
{
    /// <summary>The plugin's folder, inside that one.</summary>
    public const string FolderName = "agentic-factory";

    /// <summary>The plugin's folder when it serves this marketplace, or null when the team has its own or the files are missing.</summary>
    public string? For(MethodMarketplace chosen)
    {
        ArgumentNullException.ThrowIfNull(chosen);

        string folder = Path.Combine(installFolder, FolderName);

        return chosen.IsTheseusOwn && exists(Path.Combine(folder, ".claude-plugin", "plugin.json")) ? folder : null;
    }
}
