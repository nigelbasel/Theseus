using System.IO;
using Theseus.Model.Diagnostics;
using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Settings;
using Theseus.Model.Worktrees;

namespace Theseus.App.ViewModels;

/// <summary>
/// A worktree per repo for each workstream, one branch name across its repos (objective 2.1, worktree-per-repo): made
/// before a card's session opens, from its project row, and offered for removal, clean ones only, when it is archived.
/// </summary>
public sealed partial class ShellViewModel
{
    private IGit? _git;
    private StartRefusals? _startRefusals;
    private WorktreeStarts? _worktreeStarts;

    /// <summary>Makes a start's worktrees; the app sets it to make them off the window's thread.</summary>
    public WorktreeStarts WorktreeStarts => _worktreeStarts ??= new WorktreeStarts(() => Git, WorktreeRequestFor, (card, why) => { if (Board.Card(card.Key) is { IsLive: false }) { StartRefusals.HeldBack(card.Key, why); } }, StartRefusals.Refused) { IsUnderWay = IsUnderWay };

    /// <summary>The git every worktree is made and removed with; settable so a test can watch it.</summary>
    internal IGit Git
    {
        get => _git ??= new GitProcess();
        set => _git = value;
    }

    /// <summary>
    /// The card with its repos ready, or null with the refusal added when it must not start (AC 7, 9). A card in no
    /// project, on a trunk or none, or with either folder unset, comes back as it went in (AC 1).
    /// </summary>
    private Workstream? WithWorktrees(Workstream workstream, List<string> refusals, List<string> notes, WorktreePreparation? preparation = null)
    {
        if (WorktreeRequestFor(workstream) is not { } request)
        {
            return workstream;
        }

        WorktreePreparation prepared = preparation ?? WorktreeStarts.Prepare(request);

        if (!prepared.MayStart)
        {
            TheseusLog.Information("Refused to start {Workstream}: {Reason}", workstream.Key, prepared.Refusal);
            refusals.Add($"{workstream.Title} did not start: {prepared.Refusal}");
            StartRefusals.Refused(workstream, prepared.Refusal ?? "its worktrees could not be made");

            return null;
        }

        StartRefusals.Forget(workstream.Key);

        if (prepared.Repos.Count > 0 && prepared.Notice is { } notice)
        {
            notes.Add($"{workstream.Title} {notice}.");
        }

        (Workstream ready, IReadOnlyList<string> added) = prepared.Ready(workstream, SameFolder);

        if (added.Count > 0)
        {
            if (Board.Card(workstream.Key) is { } card)
            {
                card.Workstream = card.Workstream with { AddDirectories = ready.AddDirectories };
                Board.Persist(card);
            }

            TheseusLog.Information("Added {Count} worktree folder(s) to {Workstream}'s extra directories: {Folders}",
                added.Count, workstream.Key, string.Join(", ", added));
        }

        return ready;
    }

    // The worktrees made for a card, kept in its plan. It writes a file, so a start does it in the background.
    private void KeepFolders(string key, IReadOnlyList<string> added)
    {
        if (added.Count > 0)
        {
            _plans.Update(key, plan => plan with { AddDirs = [.. plan.AddDirs, .. added.Where(folder => !plan.AddDirs.Any(existing => SameFolder(existing, folder)))] });
        }
    }

    private StartRefusals StartRefusals => _startRefusals ??= new StartRefusals((key, why) => Board.Card(key)?.Run.StartFailure = why, rows => Chains?.WaitingForYou.SetStartRefusals(rows),
        project => Readable(project)?.Folder is { } folder ? Path.Combine(folder, ProjectFile.FileName) : null, OpenFile,
        key => StartMany(Board.Card(key) is { } card ? [card.Workstream] : [], byOwner: true), new CardJump(this).To, TellKey, IsUnderWay, () => _clock.UtcNow);

    /// <summary>What a start needs to prepare a card's worktrees, or null when it is in no readable project or has no row.</summary>
    internal WorktreeRequest? WorktreeRequestFor(Workstream workstream)
    {
        if (workstream is not { Role: not WorkstreamRole.Tester, Project: { } project, Slug: { } slug } || Readable(project) is not { File: { } file } reading)
        {
            return null;
        }

        ProjectWorkstreamRow? row = file.Workstreams.LastOrDefault(each => string.Equals(each.Slug, slug, StringComparison.OrdinalIgnoreCase));

        if (row is null)
        {
            return null;
        }

        TheseusSettings settings = _settings.Read();

        return new WorktreeRequest(row.Slug, row.Branch, row.Repos, reading.Text, project,
            file.PrimaryBranch, settings.ClonesFolder, settings.WorktreesFolder);
    }

    private WorktreeRemovalOffers WorktreeRemovals => field ??= new WorktreeRemovalOffers(() => Git, new PressesOnce(ReadShown, Log),
        () => [.. Board.Cards.Where(card => !card.Workstream.IsArchived).SelectMany(card => card.Workstream.AddDirectories.Append(card.Workstream.WorkingDirectory))],
        key => Board.ArchivedWorkstreams.Any(each => string.Equals(each.Key, key, StringComparison.OrdinalIgnoreCase)),
        list => AskChecklist?.Invoke(new ChecklistViewModel(list)), Added);

    private void Added(string text) => Extend(string.IsNullOrWhiteSpace(Notice) ? text : $"{Notice} {text}");

    // Ends once the user has answered and what they chose is removed.
    private Task OfferWorktreeRemoval(IReadOnlyList<WorkstreamCardViewModel> archived)
    {
        List<ArchivedWorktrees> cards = [.. archived.Select(card => (card.Key, Request: WorktreeRequestFor(card.Workstream)))
            .Where(each => each.Request is not null).Select(each => new ArchivedWorktrees(each.Key, each.Request!))];

        return _settings.Read().WorktreesFolder is { Length: > 0 } folder && AskChecklist is not null && cards.Count > 0
            ? WorktreeRemovals.Offer(folder, cards) : Task.CompletedTask;
    }
}
