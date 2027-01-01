using System.Windows.Input;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>
/// What the project view's buttons run. Every command is always there: one this host cannot run says why, and its
/// button shows disabled with that reason rather than being left out.
/// </summary>
public interface IProjectCommands
{
    ICommand? GoBack { get; }

    ICommand? GoForward { get; }

    Theseus.Model.Reporting.Time.TimeTotals Times { get; }

    /// <summary>Runs what the view does in the background, named on the busy line.</summary>
    ShownWork Work => ShownWork.Unshown;

    /// <summary>Why a command cannot run here, or null when it can.</summary>
    string? WhyNot(ProjectCommand command);

    /// <summary>Why a card's button cannot run now, or null when it can.</summary>
    string? WhyNotFor(string card, StageAction action);

    ProjectRunStart? WhoStarts(string card);

    bool ReportOpened(string link, DateTimeOffset at);

    IReadOnlyList<PieceActionViewModel> CardActions(PieceOfWork piece);

    /// <summary>Told when another box, stage or heading is selected, or none.</summary>
    void SelectionMoved();

    IReadOnlyList<PieceActionViewModel> CardMenu(PieceOfWork piece, IReadOnlyList<PieceActionViewModel> onItsBox);

    IReadOnlyList<ProposalRowViewModel> ProposalsOf(string card);

    void Notice(string text);

    void Jumped(string? place);

    void OpenSpec(SpecAtGate spec);

    void AcceptSpec(SpecAtGate spec);

    void Focus(string card);

    void Start(string card);

    void Stop(string card);

    void OpenPath(string path);

    void AddToProject(string project, string card);

    void OpenReport(string link, DateTimeOffset at, string document);

    void ShowRecords(PieceOfWork piece, string? stage);

    void OpenLinks(string card);

    void TellCard(string card, string text);

    void ReviewProposal(string proposal);

    void AnswerStartRequest(string request, bool allow);

    void AnswerQuestion(string card, string? answer);

    void LeavePaused(string card, DateTimeOffset since);

    void ClearVerifiers(string project);

    void ResetBreaker(string card);

    void ResetBreakerAndStart(string card);

    void StartChecksAgain(string card);

    void RunChecksAgain(string card);

    void AcceptAsItStands(string card, string reason);

    void SendBack(string card, string note);

    void StopStuckCard(string card);

    string? ChecksHoldOnceLifted(string card);

    string? WordsHold(string card);

    string? ChecksHold(string card);

    void ClearChecks(string card);

    IReadOnlyList<PieceActionViewModel> StalledChecksActions(PieceOfWork piece);

    void GoToPlace(ViewPlace place);

    void OpenCard(string card);

    void OpenOptions();

    void UndoClearVerifiers(string project);

    void DismissClearUp(string project);

    void CloseProject(string project);

    void ArchiveProject(string project);

    void KeepInProject(string card, string project);

    void MakeOverview(OverviewRequest request);

    void AskOverviewProse(OverviewRequest request, string lead);

    /// <summary>Everything the user sent back, oldest first. Reads a file, so it is called in the background.</summary>
    IReadOnlyList<SentBack> SentBack();
}
