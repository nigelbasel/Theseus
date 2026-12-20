using System.Diagnostics;
using System.IO;
using Theseus.Model.Proposals;

namespace Theseus.App.ViewModels;

/// <summary>
/// One workstream a session has proposed, under Proposed in the Chains tab. Review opens the proposal
/// window, whose Approve makes the card and whose Reject turns it down; Cancel there leaves it pending.
/// </summary>
public sealed class ProposalRowViewModel : ObservableObject
{
    /// <summary>Creates the row for one pending proposal.</summary>
    /// <param name="proposal">The proposal.</param>
    /// <param name="requesterTitle">The proposing card's title, or its key when it is not on the board.</param>
    /// <param name="colorHex">The proposing card's colour, as the row's left border.</param>
    /// <param name="review">Opens the proposal window for this proposal.</param>
    /// <param name="showBrief">Shows the brief in Theseus's Markdown view; null opens it with the system's handler.</param>
    public ProposalRowViewModel(WorkstreamProposal proposal, string requesterTitle, string colorHex,
        Action<WorkstreamProposal> review, Action<string>? showBrief = null)
    {
        Proposal = proposal;
        RequesterTitle = requesterTitle;
        ColorHex = colorHex;

        ReviewCommand = new Command(_ => review(proposal));
        OpenBriefCommand = new Command(_ => (showBrief ?? Open)(proposal.Request.Brief), _ => File.Exists(proposal.Request.Brief), this);
    }

    /// <summary>The proposal shown.</summary>
    public WorkstreamProposal Proposal { get; }

    /// <summary>Who proposed it.</summary>
    public string RequesterTitle { get; }

    /// <summary>The proposing card's colour.</summary>
    public string ColorHex { get; }

    /// <summary>"Auth research proposes Cache spike".</summary>
    public string Heading => $"{RequesterTitle} proposes {Proposal.Request.Title}";

    /// <summary>Whether it reports back, and why it is wanted.</summary>
    public string Detail => string.Join(" ", new[]
    {
        Proposal.Request.ReportBack ? "Reports back when done." : "Carries the work on.",
        Proposal.Request.Reason is { } reason ? $"“{reason}”" : string.Empty,
    }.Where(part => part.Length > 0));

    /// <summary>What it must produce.</summary>
    public string DoneCriteria => $"Done when: {Proposal.Request.DoneCriteria}";

    /// <summary>The warnings worked out when it arrived, one per line.</summary>
    public string Warnings => string.Join("\n", Proposal.Warnings.Select(warning => $"⚠ {warning}"));

    /// <summary>The session that sent it, which subagents share, so the row says it was an agent.</summary>
    public string Evidence =>
        $"Agent-originated: session {Proposal.SessionId}, {Proposal.CreatedUtc.ToLocalTime():ddd HH:mm}. Brief {Proposal.Request.Brief}";

    /// <summary>Opens the proposal window.</summary>
    public Command ReviewCommand { get; }

    /// <summary>Opens the brief.</summary>
    public Command OpenBriefCommand { get; }

    private static void Open(string path)
    {
        if (File.Exists(path))
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
    }
}
