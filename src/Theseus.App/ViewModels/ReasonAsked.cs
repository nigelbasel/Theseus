using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>A decision that needs the user's reason, as they are asked for it.</summary>
/// <param name="Title">The window's title.</param>
/// <param name="Question">What the reason is for, and what becomes of it.</param>
/// <param name="Action">The button that gives it, with its access key.</param>
public sealed record ReasonAsked(string Title, string Question, string Action)
{
    /// <summary>A report goes back.</summary>
    public static readonly ReasonAsked ToSendBackAReport = new("Send the report back",
        "Why it goes back: the card is given your words as its next instruction.", "_Send it back");

    /// <summary>A link is satisfied though its writer handed nothing in.</summary>
    public static readonly ReasonAsked ToAcceptWithoutAReport = new("Accept without a report",
        "Why it is accepted with no report. No criteria are ticked, and your reason is kept with the link.", "_Accept without a report");

    /// <summary>A document is no longer asked for.</summary>
    public static readonly ReasonAsked ToCloseAsNotNeeded = new("Not needed",
        "Why the document is not needed. Nobody waits for it any more, and your reason is kept with the link.", "_Close the link");

    /// <summary>A link is satisfied without reading what was handed in.</summary>
    public static readonly ReasonAsked ToMarkSatisfied = new("Mark satisfied",
        "Why it is satisfied. Your reason is kept with the link.", "_Mark satisfied");

    /// <summary>A spec or rule goes back.</summary>
    public ReasonAsked(SpecAtGate spec) : this($"Send the {(spec.IsRule ? "rule" : "spec")} of {spec.Slug} back",
        "Why it goes back: its card is given your words as its next instruction.", "_Send it back")
    {
    }
}
