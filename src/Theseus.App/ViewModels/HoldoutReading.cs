using Theseus.Model.Links;

namespace Theseus.App.ViewModels;

/// <summary>
/// Each project's holdout folder and the work its scenarios name, as read from disk at one refresh: read off the window's
/// thread, then applied to <see cref="HoldoutChecks"/> on it.
/// </summary>
/// <param name="ChosenByProject">The folders chosen per project when it was read.</param>
/// <param name="ByProject">Each project's folder, and whether it holds scenarios.</param>
/// <param name="CheckedWork">The work each project's scenarios name in their Checks lines.</param>
/// <param name="BeingWritten">The folders a scenario-writing card is already writing.</param>
/// <param name="Unread">Projects whose folder could not be read: whether a build is named there is unknown, not "no".</param>
/// <param name="BesideRepo">The <c>&lt;repo&gt;-holdout</c> folder beside each project's home clone, when it has one.</param>
public sealed record HoldoutReading(
    IReadOnlyDictionary<string, string> ChosenByProject,
    IReadOnlyDictionary<string, (HoldoutLocation Location, bool HasScenarios)> ByProject,
    IReadOnlyDictionary<string, IReadOnlySet<string>> CheckedWork,
    IReadOnlySet<string> BeingWritten,
    IReadOnlySet<string> Unread,
    IReadOnlyDictionary<string, string?> BesideRepo)
{
    /// <summary>Nothing read yet.</summary>
    public static HoldoutReading Empty { get; } = new(
        new Dictionary<string, string>(), new Dictionary<string, (HoldoutLocation, bool)>(), new Dictionary<string, IReadOnlySet<string>>(),
        new HashSet<string>(), new HashSet<string>(), new Dictionary<string, string?>());

    public IReadOnlyList<HoldoutFolderEntry>? Listed { get; private init; }

    public bool IsListed => Listed is not null && GuardedEntries is { } guarded && Listed.Take(guarded.Count).SequenceEqual(guarded);

    public IReadOnlyList<HoldoutFolderEntry> Entries =>
        [.. ByProject.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Select(pair => new HoldoutFolderEntry(pair.Key.Length == 0 ? HoldoutLocation.AdHocFolder : pair.Key, pair.Value.Location.Folder,
                pair.Value.Location.Source))];

    public IReadOnlyList<HoldoutFolderEntry> GuardedEntries =>
        [.. Entries.Where(entry => entry.Folder.Length > 0),
            .. BesideRepo.Where(each => each.Value is not null
                                        && !string.Equals(each.Value, ByProject[each.Key].Location.Folder, StringComparison.OrdinalIgnoreCase))
                .OrderBy(each => each.Key, StringComparer.OrdinalIgnoreCase)
                .Select(each => new HoldoutFolderEntry(each.Key, each.Value!, HoldoutSource.BesideRepo))];

    /// <summary>It with no folder for a project whose folder the guard does not protect; whether its scenarios name a build is then unknown.</summary>
    public HoldoutReading Guarded(IReadOnlyList<HoldoutFolderEntry> listed)
    {
        Dictionary<string, (HoldoutLocation Location, bool HasScenarios)> guarded = ByProject.ToDictionary(pair => pair.Key,
            pair => pair.Value.Location.IfGuarded(listed) is { Source: not HoldoutSource.NotListed } ? pair.Value : (pair.Value.Location.IfGuarded(listed), false),
            StringComparer.OrdinalIgnoreCase);

        return this with
        {
            ByProject = guarded,
            Listed = listed,
            Unread = new HashSet<string>([.. Unread, .. guarded.Where(pair => pair.Value.Location.Source == HoldoutSource.NotListed).Select(pair => pair.Key)],
                StringComparer.OrdinalIgnoreCase),
        };
    }

    public HoldoutReading ComparedWith(string list) => this with { Listed = HoldoutFolderFile.Read(list) };
}
