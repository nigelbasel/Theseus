namespace Theseus.App.ViewModels;

/// <summary>Why a card's commands cannot run just now, in the same words wherever they are offered. Asked only of a command that is off.</summary>
/// <param name="card">The card.</param>
public sealed class CardReasons(WorkstreamCardViewModel card)
{
    /// <summary>Why Start is off, given why Theseus can start no session at all, or null when it can.</summary>
    public string Start(string? cannotLaunch) => card.Run.State.WhyNoStart ?? cannotLaunch ?? $"{card.Title} cannot start just now";

    /// <summary>Why Stop is off.</summary>
    public string Stop => card.Run.State.WhyNoStop ?? $"{card.Title} has no session to stop";

    /// <summary>Why Resume the last conversation is off.</summary>
    public string Resume => card.IsLive ? $"{card.Title} is running" : card.ResumeTooltip;

    /// <summary>Why Start fresh from the handoff is off.</summary>
    public string StartFresh => card.IsLive ? $"{card.Title} is running" : $"{card.Title} cannot start just now";

    /// <summary>Why Exit session is off.</summary>
    public string ExitSession => $"{card.Title} has no session waiting to exit";

    /// <summary>Why Spawn follow-on is off.</summary>
    public string SpawnFollowOn => $"{card.Title} cannot hand over to a new card just now";

    /// <summary>Why Rename handover is off.</summary>
    public string RenameHandoff => $"{card.Title}'s handover already matches its title";

    /// <summary>Why a command every card has is off.</summary>
    public string Other => $"{card.Title} cannot be changed just now";
}
