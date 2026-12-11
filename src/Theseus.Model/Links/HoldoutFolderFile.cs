using System.Text.Json;
using Theseus.Model.Diagnostics;
using Theseus.Model.Persistence;

namespace Theseus.Model.Links;

/// <summary>
/// <c>%LOCALAPPDATA%\Theseus\holdout-folders.json</c> (1.1e AC 6e): the holdout folders in force, one per project and one
/// for ad hoc cards, written by Theseus whenever they change, so the holdout guard protects exactly what the board uses.
/// A session never writes it: the guard refuses the file tools there.
/// </summary>
public static class HoldoutFolderFile
{
    /// <summary>The file's name in Theseus's data folder.</summary>
    public const string FileName = "holdout-folders.json";

    private sealed record Listed(IReadOnlyList<HoldoutFolderEntry>? Folders);

    /// <summary>Where it is.</summary>
    public static string PathIn(string? localAppData = null) =>
        Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Theseus", FileName);

    /// <summary>The folders listed: none when there is no file, and null when there is one that cannot be read.</summary>
    public static IReadOnlyList<HoldoutFolderEntry>? Read(string path)
    {
        try
        {
            IReadOnlyList<HoldoutFolderEntry> folders = JsonSerializer.Deserialize<Listed>(ReadText(path), TheseusJson.Readable)?.Folders
                                                        ?? throw new JsonException("It lists no folders.");

            return [.. folders.OfType<HoldoutFolderEntry>().Where(entry => !string.IsNullOrWhiteSpace(entry.Folder))];
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return [];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            TheseusLog.Warning(exception, "The holdout folders in {Path} could not be read, so the file is left as it is", path);

            return null;
        }
    }

    private static string ReadText(string path)
    {
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using StreamReader reader = new(stream);

        return reader.ReadToEnd();
    }

    /// <summary>
    /// Writes the folders in force, with every folder listed before kept (review of PR 7, finding 5): a folder leaves the
    /// guard's care only when the owner says, never because a convention changed, a card went or a project file was
    /// edited. A file that cannot be read is left alone, for the next call to try again. Whether it wrote.
    /// </summary>
    public static bool Write(string path, IReadOnlyList<HoldoutFolderEntry> inForce)
    {
        ArgumentNullException.ThrowIfNull(inForce);

        // While a file is being replaced, or after a crash then, there is none: only the version before it, as .bak.
        if (Read(path) is not { } listed || (listed.Count > 0 ? listed : Read(path + ".bak")) is not { } kept)
        {
            return false;
        }

        List<HoldoutFolderEntry> folders = inForce.Concat(kept.Where(before => !inForce.Any(now =>
                string.Equals(Path.TrimEndingDirectorySeparator(now.Folder), Path.TrimEndingDirectorySeparator(before.Folder),
                    StringComparison.OrdinalIgnoreCase))))
            .ToList();

        if (folders.SequenceEqual(listed))
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            AtomicFile.WriteAllText(path, JsonSerializer.Serialize(new Listed(folders), TheseusJson.Readable));

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            TheseusLog.Warning(exception, "The holdout folders could not be written to {Path}", path);

            return false;
        }
    }
}
