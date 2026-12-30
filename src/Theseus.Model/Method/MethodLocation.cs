namespace Theseus.Model.Method;

/// <summary>Where the method is read from.</summary>
/// <param name="Folder">The folder holding <c>method/</c> and <c>plugin/</c>.</param>
/// <param name="IsInstalledCopy">Whether it is a copy Theseus keeps, the one that comes with it or the team's plugin, which an update replaces.</param>
public sealed record MethodLocation(string Folder, bool IsInstalledCopy)
{
    /// <summary>What the window's top line says of it.</summary>
    public string Said => IsInstalledCopy
        ? $"{Folder} (a copy: edits here are replaced when Theseus or its method plugin updates)"
        : Folder;
}
