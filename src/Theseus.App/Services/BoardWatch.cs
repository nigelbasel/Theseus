using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Model.Settings;

namespace Theseus.App.Services;

/// <summary>Reads the board as it stands for the looks over projects.</summary>
/// <param name="shell">The board.</param>
/// <param name="stores">The stores, for the cards' events.</param>
/// <param name="snapshots">The cards as the last refresh left them.</param>
/// <param name="settings">Theseus's settings.</param>
/// <param name="links">Every link.</param>
/// <param name="readable">The projects that read.</param>
public sealed class BoardWatch(ShellViewModel shell, ShellStores stores, BoardSnapshotSource snapshots, ISettingsStore settings, Func<IReadOnlyList<Link>> links,
    Func<IEnumerable<string>> readable)
{
    /// <summary>What the looks read, and do through it.</summary>
    public ProjectWatchShell Shell => new()
    {
        Stores = stores,
        Cards = () => snapshots.Current.Cards,
        IsArchiveShown = () => shell.Board.ShowArchived || snapshots.Current.ShowsArchive,
        RequestOf = card => shell.MemberOf(card.Key) is { } member
            ? shell.WorktreeRequestFor(card.Workstream with { Project = member.Project, Slug = member.Slug }) : null,
        Grants = () => settings.Read().ProjectBranchRules,
        Projects = () => readable().Select(project => shell.ProjectReadingOf(project)?.File).OfType<ProjectFile>(),
        LeadOfProject = file => ProjectLead.KeyOf(file, settings.Read().ProjectLeads),
        IsHeld = key => snapshots.Current.Card(key)?.Workstream is not { } card || new HeldCard(settings.Read())
            .HoldsWaitsOf(card with { Project = shell.MemberOf(key)?.Project }),
        Links = links,
        IsRunning = shell.Started,
        LeadOf = shell.CheckCards.LeadOf,
        TellLead = (card, text) => shell.CheckCards.TellLead(card, text),
        OffThread = shell.InBackground,
        Git = shell.Git,
        Now = () => DateTimeOffset.UtcNow,
    };
}
