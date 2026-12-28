using System.Diagnostics;
using System.IO;
using Theseus.Model.Links;

namespace Theseus.App.ViewModels;

/// <summary>A link whose card ended without handing in its document, and the three ways on: ask for it, do without it, or stop waiting.</summary>
public sealed class LostReportViewModel : ObservableObject
{
    private string _refusal = string.Empty;

    /// <summary>Creates it for one link.</summary>
    /// <param name="link">The link.</param>
    /// <param name="writer">The name of the card that ended.</param>
    /// <param name="handoff">That card's handoff, or null.</param>
    /// <param name="decisions">What carries out each way on.</param>
    public LostReportViewModel(Link link, string writer, string? handoff, LinkDecisions decisions)
    {
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(decisions);

        Text = $"{writer} ended without handing in its document.";
        AskForReportCommand = new Command(_ => Refusal = decisions.AskForReport(link) ?? string.Empty);
        AcceptWithoutReportCommand = new Command(_ =>
            Refusal = decisions.With(ReasonAsked.ToAcceptWithoutAReport, link.Id, decisions.AcceptWithoutReport));
        NotNeededCommand = new Command(_ => Refusal = decisions.With(ReasonAsked.ToCloseAsNotNeeded, link.Id, decisions.CloseAsNotNeeded));
        OpenHandoffCommand = new Command(_ => Open(handoff), _ => File.Exists(handoff), this);
    }

    private static void Open(string? handoff)
    {
        if (handoff is not null)
        {
            Process.Start(new ProcessStartInfo(handoff) { UseShellExecute = true });
        }
    }

    /// <summary>What happened.</summary>
    public string Text { get; }

    /// <summary>Why the last action was refused, or nothing.</summary>
    public string Refusal
    {
        get => _refusal;
        private set => Set(ref _refusal, value);
    }

    /// <summary>Has the card write its document and hand it in.</summary>
    public Command AskForReportCommand { get; }

    /// <summary>Accepts the link without the document, for a reason.</summary>
    public Command AcceptWithoutReportCommand { get; }

    /// <summary>Closes the link, for a reason.</summary>
    public Command NotNeededCommand { get; }

    /// <summary>Opens the card's handoff.</summary>
    public Command OpenHandoffCommand { get; }
}
