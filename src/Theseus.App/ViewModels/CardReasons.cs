using System.IO;
using Theseus.Model.Launching;
using Theseus.Model.Stopping;

namespace Theseus.App.ViewModels;

/// <summary>Why a card's commands cannot run just now, in the same words wherever they are offered. Asked only of a command that is off.</summary>
/// <param name="card">The card.</param>
/// <param name="cannotLaunch">Why Theseus can start no session at all, or null when it can.</param>
public sealed class CardReasons(WorkstreamCardViewModel card, string? cannotLaunch = null)
{
    /// <summary>Why Start, and Start fresh from the handoff, are off.</summary>
    public string Start => WhyNoStart ?? $"{card.Title} cannot start just now";

    /// <summary>Why Stop is off.</summary>
    public string Stop => card.Run.State.WhyNoStop ?? $"{card.Title} has no session to stop";

    /// <summary>Why Resume the last conversation is off.</summary>
    public string Resume => WhyNoStart ?? (card.CanResume ? $"{card.Title} cannot start just now" : $"{card.Title} has no conversation to resume");

    /// <summary>Why Exit session is off.</summary>
    public string ExitSession => $"{card.Title} has no session waiting to exit";

    /// <summary>Why Spawn follow-on is off.</summary>
    public string SpawnFollowOn => card.IsArchived ? $"{card.Title} is archived: restore it first" : "Another new workstream is open or still being made";

    /// <summary>Why Rename handover is off.</summary>
    public string RenameHandoff
    {
        get
        {
            string file = HandoffPath.For(card.Workstream);

            return string.Equals(Path.GetFileName(file), Path.GetFileName(HandoffRename.Target(file, card.Title)), StringComparison.OrdinalIgnoreCase)
                ? $"{card.Title}'s handover already matches its title"
                : card.IsLive || card.Run.State.IsChanging ? $"{card.Title} has a session: its handover can be renamed once it stops"
                : $"{card.Title}'s handover is not there to rename, another card uses it, or a file already has the new name";
        }
    }

    /// <summary>Why a command every card has is off.</summary>
    public string Other => $"{card.Title} cannot be changed just now";

    private string? WhyNoStart => card.Run.State.WhyNoStart
        ?? (card.IsArchived ? $"{card.Title} is archived: restore it first" : null)
        ?? (string.IsNullOrWhiteSpace(card.Workstream.Prompt) ? $"{card.Title} has no prompt to start with: write one in its Properties" : null)
        ?? cannotLaunch;
}
