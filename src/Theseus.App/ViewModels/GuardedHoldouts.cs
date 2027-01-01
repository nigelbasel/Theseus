using Theseus.Model.Domain;
using Theseus.Model.Links;

namespace Theseus.App.ViewModels;

/// <summary>
/// Reads the holdout folders, and lists them for the holdout guard before giving the reading back. The guard is another
/// process and knows only its file, so a folder is not in force here before the guard protects it.
/// </summary>
/// <param name="checks">Finds the folders.</param>
/// <param name="list">The guard's file.</param>
/// <param name="wasDamaged">Told when the file was damaged and made again.</param>
/// <param name="log">Told which folders were listed.</param>
public sealed class GuardedHoldouts(HoldoutChecks checks, string list, Action wasDamaged, Action<string, object?[]> log)
{
    private readonly Lock _listing = new();

    /// <summary>
    /// The folders as they are now, listed for the guard with every folder it had already. Goes to disk, so it is not for the
    /// window's thread. When the file cannot be written the reading is given all the same, and the next one tries again.
    /// </summary>
    public HoldoutReading Read(IReadOnlyDictionary<string, string> chosenByProject, Func<string, HoldoutConvention> convention, IEnumerable<Workstream> cards)
    {
        HoldoutReading read = checks.Read(chosenByProject, convention, cards);

        // Each write adds to what the file lists, so two at once would lose what the first added.
        lock (_listing)
        {
            HoldoutReading reading = read.ComparedWith(list);

            if (reading.IsListed
                || !HoldoutFolderFile.Write(list, reading.GuardedEntries, reading.Listed is { Count: > 0 } listed ? listed : checks.LastListed, wasDamaged))
            {
                return reading;
            }

            log("Listed the holdout folders for the guard: {Folders}",
                [string.Join("; ", reading.Entries.Select(entry => $"{entry.Project}: {entry.Folder} ({entry.HowFound})"))]);

            return reading.ComparedWith(list);
        }
    }
}
