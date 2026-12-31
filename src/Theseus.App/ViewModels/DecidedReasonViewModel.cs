using Theseus.Model.Links;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>A decision the user gave a reason for: on one of a card's links, closed ones included, or on a spec it wrote.</summary>
public sealed class DecidedReasonViewModel
{
    /// <summary>A decision on a link.</summary>
    /// <param name="reason">What was decided, and why.</param>
    /// <param name="between">The cards the link joins, in titles.</param>
    public DecidedReasonViewModel(LinkReason reason, string between)
        : this(reason.Decided, reason.AtUtc, reason.Reason) => Heading += $" · {between}";

    /// <summary>A spec, or a bug's rule, sent back to the card that wrote it.</summary>
    public DecidedReasonViewModel(SentBack sent)
        : this(sent.What == "rule" ? "Rule sent back" : "Spec sent back", sent.AtUtc, sent.Reason)
    {
    }

    private DecidedReasonViewModel(string decided, DateTimeOffset atUtc, string words)
    {
        AtUtc = atUtc;
        Heading = $"{decided}, {atUtc.ToLocalTime():d MMM HH:mm}";
        Words = words;
    }

    /// <summary>When it was decided.</summary>
    public DateTimeOffset AtUtc { get; }

    /// <summary>What was decided, when, and on which link.</summary>
    public string Heading { get; }

    /// <summary>The reason, exactly as typed.</summary>
    public string Words { get; }
}
