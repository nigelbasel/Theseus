using System.IO;
using Theseus.Model.Links;

namespace Theseus.App.ViewModels;

/// <summary>
/// One row under Needs you in the Chains tab: a report waiting for the user, or a report that was never sent by a card he
/// has finished with. A report opens in the Report window, where it is accepted or sent back.
/// </summary>
public sealed class NeedsYouRowViewModel : ObservableObject
{
    /// <summary>Creates the row for one link.</summary>
    /// <param name="heading">"Writer → reader", in titles.</param>
    /// <param name="detail">The verdict and document of a report, or that its card ended without one.</param>
    /// <param name="colorHex">The writing card's colour, as the row's left border.</param>
    /// <param name="isSetAside">Whether Not yet was pressed on this report, which sorts it last.</param>
    /// <param name="read">Opens the report in the Report window.</param>
    /// <param name="notYet">Sets the report aside until it changes.</param>
    /// <param name="lost">The ways on when no report was handed in, or null when one was.</param>
    public NeedsYouRowViewModel(Link link, LinkState state, string heading, string detail, string colorHex,
        bool isSetAside, Action<string> read, Action<NeedsYouRowViewModel> notYet, LostReportViewModel? lost)
    {
        Link = link;
        State = state;
        Heading = heading;
        Detail = detail;
        ColorHex = colorHex;
        IsSetAside = isSetAside;
        Lost = lost;

        OpenReportCommand = new Command(_ => read(link.Id), _ => link.LatestReport?.Document is { } path && File.Exists(path), this);
        NotYetCommand = new Command(_ => notYet(this), _ => !IsSetAside, this);
    }

    /// <summary>The link this row is about.</summary>
    public Link Link { get; }

    /// <summary>Reported or ReportLost.</summary>
    public LinkState State { get; }

    /// <summary>Whether this is a report waiting to be confirmed, rather than a lost one.</summary>
    public bool IsReported => State == LinkState.Reported;

    /// <summary>The ways on when the card ended without handing in its document, or null when it did hand it in.</summary>
    public LostReportViewModel? Lost { get; }

    /// <summary>The glyph before the heading: ? for a report to confirm, ! for a lost one.</summary>
    public string Glyph => IsReported ? "?" : "!";

    /// <summary>"Writer → reader".</summary>
    public string Heading { get; }

    /// <summary>The verdict, time and document of a report, or that its card ended without one.</summary>
    public string Detail { get; }

    /// <summary>The writer's colour.</summary>
    public string ColorHex { get; }

    /// <summary>When the report arrived and the session that sent it, for the tooltip.</summary>
    public string Evidence => Link.LatestReport is { } report
        ? $"Agent-originated: sent by session {report.SessionId} at {report.AtUtc.ToLocalTime():yyyy-MM-dd HH:mm}.{Environment.NewLine}{report.Summary}"
        : "No report was sent.";

    /// <summary>Whether Not yet was pressed, so it sorts below the others.</summary>
    public bool IsSetAside { get; }

    /// <summary>
    /// Beside the greyed Not yet, what pressing it did, since a greyed button says nothing; the button
    /// itself keeps its label, because a label never changes with state (baseline W17, W30; finding A8).
    /// </summary>
    public string SetAsideText => IsSetAside ? "Set aside: still unconfirmed" : string.Empty;

    /// <summary>Opens the reported document.</summary>
    public Command OpenReportCommand { get; }

    /// <summary>Leaves the report as it is and moves it below the others.</summary>
    public Command NotYetCommand { get; }
}
