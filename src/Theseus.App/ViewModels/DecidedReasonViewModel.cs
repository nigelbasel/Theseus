using Theseus.Model.Links;

namespace Theseus.App.ViewModels;

/// <summary>A decision the user gave a reason for on one of a card's links, whether or not the link still stands.</summary>
/// <param name="reason">What was decided, and why.</param>
/// <param name="between">The cards the link joins, in titles.</param>
public sealed class DecidedReasonViewModel(LinkReason reason, string between)
{
    /// <summary>What was decided, when, and on which link.</summary>
    public string Heading { get; } = $"{reason.Decided}, {reason.AtUtc.ToLocalTime():d MMM HH:mm} · {between}";

    /// <summary>The reason, exactly as typed.</summary>
    public string Words { get; } = reason.Reason;
}
