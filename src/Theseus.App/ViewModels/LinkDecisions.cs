using Theseus.Model.Links;

namespace Theseus.App.ViewModels;

/// <summary>What the user can decide about a link from its row. A decision that gives a sentence gives why it was refused, or null when it was done.</summary>
/// <param name="AskReason">Asks for a reason; null when cancelled.</param>
/// <param name="AskForReport">Has the writer's card write its document and hand it in.</param>
/// <param name="AcceptWithoutReport">Accepts the link though nothing was handed in, for a reason.</param>
/// <param name="CloseAsNotNeeded">Stops asking for the document, for a reason.</param>
/// <param name="Satisfy">Marks the link satisfied, for a reason.</param>
/// <param name="SendBack">Sends the document handed in back to its card, for a reason, and says itself what came of it.</param>
public sealed record LinkDecisions(
    Func<ReasonAsked, string?> AskReason,
    Func<Link, string?> AskForReport,
    Func<string, string, string?> AcceptWithoutReport,
    Func<string, string, string?> CloseAsNotNeeded,
    Func<string, string, string?> Satisfy,
    Action<string, string> SendBack)
{
    /// <summary>Asks for the reason, then decides with it word for word; empty when it was done or the user cancelled.</summary>
    public string With(ReasonAsked asked, string link, Func<string, string, string?> decide) =>
        AskReason(asked) is { } reason && !string.IsNullOrWhiteSpace(reason) ? decide(link, reason) ?? string.Empty : string.Empty;

    /// <summary>Asks for the reason, then sends the document back with it word for word, unless the user cancelled.</summary>
    public void SendBackWithReason(string link)
    {
        if (AskReason(ReasonAsked.ToSendBackAReport) is { } reason && !string.IsNullOrWhiteSpace(reason))
        {
            SendBack(link, reason);
        }
    }
}
