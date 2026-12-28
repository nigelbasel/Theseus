namespace Theseus.Model.Projects;

/// <summary>The lead cards of several projects, so a card can be asked whether it leads one.</summary>
/// <param name="files">The projects' files.</param>
/// <param name="chosen">The leads chosen in Project properties, by project folder name.</param>
public sealed class ProjectLeads(IEnumerable<ProjectFile> files, IReadOnlyDictionary<string, string> chosen)
{
    /// <summary>The leads' card keys.</summary>
    public IReadOnlySet<string> Keys { get; } =
        files.Select(file => ProjectLead.KeyOf(file, chosen)).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
}
