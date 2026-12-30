namespace Theseus.Model.Method;

/// <summary>Where the method is read from.</summary>
/// <param name="Folder">The folder holding <c>method/</c> and <c>plugin/</c>.</param>
/// <param name="IsInstalledCopy">Whether it is the method plugin's copy, which an update of Theseus or of the plugin replaces.</param>
public sealed record MethodLocation(string Folder, bool IsInstalledCopy)
{
    /// <summary>What the window's top line says of it.</summary>
    public string Said => IsInstalledCopy
        ? $"{Folder} (a copy: an update replaces it, and any edits made here)"
        : Folder;
}
