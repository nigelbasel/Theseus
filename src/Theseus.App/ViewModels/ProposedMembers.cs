using System.Collections.Concurrent;
using System.IO;
using Theseus.Model.Projects;
using Theseus.Model.Proposals;

namespace Theseus.App.ViewModels;

/// <summary>
/// The project rows of cards made from proposals by a project's own cards. A row is written before its card is made, so a
/// project that cannot take the card leaves nothing on the main board.
/// </summary>
/// <param name="projectOf">A card's project, by its key, or null for one in none.</param>
/// <param name="fileOf">A project's file, or null while it does not read.</param>
/// <param name="change">Changes a project's file at once.</param>
public sealed class ProposedMembers(Func<string, string?> projectOf, Func<string, ProjectFile?> fileOf, Action<string, Action<Project>> change)
{
    private readonly ConcurrentDictionary<string, (string Project, string Objective, string Slug)> _placed = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The project a proposal's card joins, from the board, so asked on the window's thread.</summary>
    public string? ProjectOf(WorkstreamProposal proposal) => projectOf((proposal ?? throw new ArgumentNullException(nameof(proposal))).RequesterKey);

    /// <summary>Writes the row of the card about to be made; why its project cannot take it, or null when it can or the proposer is in none.</summary>
    /// <param name="project">The project its proposer is in, if any.</param>
    /// <param name="proposal">The proposal.</param>
    /// <param name="key">The key the card will have.</param>
    public string? Place(string? project, WorkstreamProposal proposal, string key)
    {
        ArgumentNullException.ThrowIfNull(proposal);

        if (project is null)
        {
            return null;
        }

        if (fileOf(project) is not { } file)
        {
            return $"{project}'s project.md does not read, so it cannot take the card.";
        }

        if (ProposalRow.For(file, proposal.Request, key) is not { } placed)
        {
            return ProposalRow.WhyNot(file, proposal.Request) ?? $"{project} has no free records folder name for it: name one (slug).";
        }

        try
        {
            change(project, plan => plan.AddMember(placed.Objective, placed.Row));
        }
        catch (Exception exception) when (exception is ProjectEditRefusedException or IOException or UnauthorizedAccessException)
        {
            return $"its row could not be written in {project}: {exception.Message}";
        }

        _placed[key] = (project, placed.Objective, placed.Row.Slug);

        return null;
    }

    /// <summary>Takes back the row of a card that was not made after all.</summary>
    public void TakeBack(string key)
    {
        if (_placed.TryRemove(key, out (string Project, string Objective, string Slug) placed))
        {
            change(placed.Project, plan => plan.RemoveMember(key));
        }
    }

    /// <summary>Puts a card just made in the project its row was written in; what to say of it, or null when it is in none.</summary>
    public string? Join(WorkstreamCardViewModel card)
    {
        ArgumentNullException.ThrowIfNull(card);

        if (!_placed.TryRemove(card.Key, out (string Project, string Objective, string Slug) placed))
        {
            return null;
        }

        card.Workstream = card.Workstream with { Project = placed.Project, Slug = placed.Slug };

        return $"Created {card.Title}, in {placed.Project} as {placed.Slug} under objective {placed.Objective}.";
    }
}
