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

    /// <summary>Added to the list's path, with a number: a copy kept of a damaged one, until the owner deletes it.</summary>
    public const string DamagedCopy = ".damaged-";

    /// <summary>How many damaged copies are kept. None is deleted to make room, since the owner may not have seen it.</summary>
    public const int MostDamagedCopies = 10;

    private sealed record Listed(IReadOnlyList<HoldoutFolderEntry>? Folders);

    private sealed record ListedAsFound(IReadOnlyList<JsonElement>? Folders);

    /// <summary>Where it is.</summary>
    public static string PathIn(string? localAppData = null) =>
        Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Theseus", FileName);

    /// <summary>The folders listed: none when there is no file, and null when there is one that cannot be read.</summary>
    public static IReadOnlyList<HoldoutFolderEntry>? Read(string path) => Look(path) is { IsDamaged: false } list ? list.Folders : null;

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
        bool isGood = list is { IsDamaged: false, Folders.Count: > 0 };
        Looked source = isGood || list.IsInUse ? list : Look(path + ".bak");

        if (source.IsInUse)
        {
            return false;
        }

        IEnumerable<HoldoutFolderEntry> before = isGood ? source.Folders! : [.. lastRead ?? [], .. list.Folders ?? [], .. source.Folders ?? []];
        List<HoldoutFolderEntry> folders = [.. inForce, .. before.Where(each => !inForce.Any(now => IsSame(now, each)))
            .DistinctBy(each => Path.TrimEndingDirectorySeparator(each.Folder), StringComparer.OrdinalIgnoreCase)];

        if (!list.IsDamaged && folders.SequenceEqual(list.Folders ?? []))
        {
            return false;
        }

        string? damaged = list.IsDamaged ? path : source.IsDamaged ? path + ".bak" : null;

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            if (damaged is not null)
            {
                Keep(damaged, path);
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

    private static void Keep(string damaged, string path)
    {
        string? copy = Enumerable.Range(1, MostDamagedCopies).Select(number => $"{path}{DamagedCopy}{number}").FirstOrDefault(each => !File.Exists(each));

        if (copy is null)
        {
            TheseusLog.Warning("{Path} was not copied: {Most} damaged copies are kept already", damaged, MostDamagedCopies);

            return;
        }

        File.Copy(damaged, copy);
    }

    private static Looked Look(string path)
    {
        try
        {
            IReadOnlyList<JsonElement> found = JsonSerializer.Deserialize<ListedAsFound>(ReadText(path), TheseusJson.Readable)?.Folders
                                               ?? throw new JsonException("It lists no folders.");
            List<HoldoutFolderEntry?> entries = [.. found.Select(Whole)];

            return new Looked([.. found.Zip(entries, (text, entry) => entry ?? FolderAlone(text)).OfType<HoldoutFolderEntry>()], entries.Contains(null));
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new Looked([]);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            TheseusLog.Warning(exception, "The holdout folders in {Path} could not be read", path);

            return new Looked(exception is JsonException ? [] : null, IsDamaged: exception is JsonException);
        }
    }

    private static HoldoutFolderEntry? Whole(JsonElement text) =>
        Readable(() => text.Deserialize<HoldoutFolderEntry>(TheseusJson.Readable) is { Project: not null } entry && !string.IsNullOrWhiteSpace(entry.Folder)
            ? entry
            : null);

    // The guard needs only an entry's folder, so one it was protecting is kept whatever is wrong with the rest.
    private static HoldoutFolderEntry? FolderAlone(JsonElement text) =>
        Readable(() => text.ValueKind == JsonValueKind.Object && text.TryGetProperty("folder", out JsonElement folder)
                       && folder.ValueKind == JsonValueKind.String && folder.GetString() is { } path && !string.IsNullOrWhiteSpace(path)
            ? new HoldoutFolderEntry(string.Empty, path, HoldoutSource.Chosen)
            : null);

    private static HoldoutFolderEntry? Readable(Func<HoldoutFolderEntry?> read)
    {
        try
        {
            return read();
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static string ReadText(string path) => SaveMoves.InThisProcess.Read(path, () =>
    {
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using StreamReader reader = new(stream);

        return reader.ReadToEnd();
    });

    private sealed record Looked(IReadOnlyList<HoldoutFolderEntry>? Folders, bool IsDamaged = false)
    {
        public bool IsInUse => Folders is null;
    }
}
