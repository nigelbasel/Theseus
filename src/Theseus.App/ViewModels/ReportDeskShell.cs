using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Locks;
using Theseus.Model.Markdown;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>What the report desk asks of the board, each given by the composition root.</summary>
public sealed class ReportDeskShell
{
    /// <summary>The diagrams in a Markdown text that do not draw; null checks none.</summary>
    public Func<string, Task<IReadOnlyList<DiagramFault>>>? DiagramFaultsIn { get; init; }

    /// <summary>Every link.</summary>
    public required Func<IReadOnlyList<Link>> Links { get; init; }

    /// <summary>Opens a file in its editor.</summary>
    public required Action<string> OpenFile { get; init; }

    /// <summary>Says something on the board's notice line.</summary>
    public required Action<string> Notice { get; init; }

    /// <summary>A card's name, by key.</summary>
    public required Func<string, string> TitleOf { get; init; }

    /// <summary>Accepts a report on the user's behalf between steps; why not, or null.</summary>
    public required Func<string, string?> AcceptBetweenSteps { get; init; }

    /// <summary>Accepts a report as the user; why not, or null.</summary>
    public required Func<string, string?> Confirm { get; init; }

    /// <summary>Rejects a report with the user's reason; why not, or null.</summary>
    public required Func<string, string, string?> Reject { get; init; }

    /// <summary>Changes a project, by name, on the caller's thread.</summary>
    public required Action<string, Action<Project>> ChangeProject { get; init; }

    /// <summary>Does work away from the window's thread, saying what, then applies what it gives back.</summary>
    public required Func<string, Func<Action>, Task> InBackground { get; init; }

    /// <summary>Runs what is done in the background, named on the busy line; set by the app.</summary>
    public ShownWork Work { get; init; } = ShownWork.Unshown;

    /// <summary>Where work done in the background is logged.</summary>
    public BackgroundLog Log { get; init; } = new();

    /// <summary>Where criterion ticks are kept, or null.</summary>
    public required Func<PieceEvents?> PieceEvents { get; init; }

    /// <summary>The time now.</summary>
    public required Func<DateTimeOffset> Now { get; init; }

    /// <summary>The key of the card that works a piece, by project and slug, or null.</summary>
    public required Func<string, string, string?> CardOfPiece { get; init; }

    /// <summary>Logs a line for a card's events() without starting or telling its session.</summary>
    public required Action<string, string> LogFor { get; init; }

    /// <summary>Gives a card its next instruction: told when running, else started when it may be; what was done.</summary>
    public required Func<string, string, string> Deliver { get; init; }

    /// <summary>A card's checks summary, or null.</summary>
    public required Func<string, string?> ChecksSummaryOf { get; init; }

    /// <summary>A card's coding step, or null when Theseus does not review and test it.</summary>
    public required Func<string, CheckStepFacts?> CheckStepOf { get; init; }

    /// <summary>Whether a card's last pass of review and tests found nothing to fix.</summary>
    public required Func<string, bool> ChecksConverged { get; init; }

    /// <summary>What the user is told of a card whose review and tests were closed before they settled, or null.</summary>
    public Func<string, string?> ChecksUnsettled { get; init; } = _ => null;

    /// <summary>A card's tests as Theseus recorded them beside what its Tests card reported, once its review has passed; null before.</summary>
    public Func<string, string?> ChecksRecorded { get; init; } = _ => null;

    /// <summary>What Theseus recorded a card running, which a verifier's report is shown under.</summary>
    public Func<string, IReadOnlyList<TestRun>> RunsOf { get; init; } = _ => [];

    /// <summary>The project a card belongs to, or null.</summary>
    public required Func<string, ProjectMember?> MemberOf { get; init; }

    /// <summary>A project's file as read, or null.</summary>
    public required Func<string, ProjectFileReading?> ReadingOf { get; init; }

    public required Func<string, bool> IsRunning { get; init; }

    public required Func<string, WorkstreamRole> RoleOf { get; init; }
}
