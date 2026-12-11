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

    /// <summary>Added to the list's path: the copy kept of a damaged one, until the owner deletes it.</summary>
    public const string DamagedCopy = ".damaged";

    private sealed record Listed(IReadOnlyList<HoldoutFolderEntry>? Folders);

    /// <summary>Where it is.</summary>
    public static string PathIn(string? localAppData = null) =>
        Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Theseus", FileName);

    /// <summary>The folders listed: none when there is no file, and null when there is one that cannot be read.</summary>
    public static IReadOnlyList<HoldoutFolderEntry>? Read(string path) => Look(path).Folders;

    /// <summary>
    /// Writes the folders in force, with every folder listed before kept: a folder leaves the guard's care only when the
    /// owner says, never because a convention changed, a card went or a project file was edited. A file in use is left for
    /// the next call; a damaged or missing one is made again from the version before it and <paramref name="lastRead"/>,
    /// and a damaged one is copied first. Whether it wrote.
    /// </summary>
    public static bool Write(string path, IReadOnlyList<HoldoutFolderEntry> inForce, IReadOnlyList<HoldoutFolderEntry>? lastRead = null,
        Action? wasDamaged = null)
    {
        ArgumentNullException.ThrowIfNull(inForce);

        Looked list = Look(path);
        bool isGood = list.Folders is { Count: > 0 };
        Looked source = isGood || list.IsInUse ? list : Look(path + ".bak");

        if (source.IsInUse)
        {
            return false;
        }

        IEnumerable<HoldoutFolderEntry> before = isGood ? source.Folders! : [.. lastRead ?? [], .. source.Folders ?? []];
        List<HoldoutFolderEntry> folders = [.. inForce, .. before.Where(each => !inForce.Any(now => IsSame(now, each)))
            .DistinctBy(each => Path.TrimEndingDirectorySeparator(each.Folder), StringComparer.OrdinalIgnoreCase)];

        if (folders.SequenceEqual(list.Folders ?? []))
        {
            return false;
        }

        string? damaged = list.IsDamaged ? path : source.IsDamaged ? path + ".bak" : null;

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            if (damaged is not null)
            {
                File.Copy(damaged, path + DamagedCopy, overwrite: true);
            }

            AtomicFile.WriteAllText(path, JsonSerializer.Serialize(new Listed(folders), TheseusJson.Readable), keepsReplaced: isGood);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            TheseusLog.Warning(exception, "The holdout folders could not be written to {Path}", path);

            return false;
        }

        if (damaged is not null)
        {
            wasDamaged?.Invoke();
        }

        return true;
    }

    private static bool IsSame(HoldoutFolderEntry one, HoldoutFolderEntry other) =>
        string.Equals(Path.TrimEndingDirectorySeparator(one.Folder), Path.TrimEndingDirectorySeparator(other.Folder), StringComparison.OrdinalIgnoreCase);

    private static Looked Look(string path)
    {
        try
        {
            IReadOnlyList<HoldoutFolderEntry> folders = JsonSerializer.Deserialize<Listed>(ReadText(path), TheseusJson.Readable)?.Folders
                                                        ?? throw new JsonException("It lists no folders.");

            return new Looked([.. folders.OfType<HoldoutFolderEntry>().Where(entry => !string.IsNullOrWhiteSpace(entry.Folder))]);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new Looked([]);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            TheseusLog.Warning(exception, "The holdout folders in {Path} could not be read", path);

            return new Looked(null, IsDamaged: exception is JsonException);
        }
    }

    private static string ReadText(string path)
    {
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using StreamReader reader = new(stream);

        return reader.ReadToEnd();
    }

    private sealed record Looked(IReadOnlyList<HoldoutFolderEntry>? Folders, bool IsDamaged = false)
    {
        public bool IsInUse => Folders is null && !IsDamaged;
    }
}
