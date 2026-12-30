using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Theseus.App.ViewModels;
using Theseus.Model.Abstractions;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Locks;
using Theseus.Model.Persistence;
using Theseus.Model.Projects;
using Theseus.Model.Settings;

namespace Theseus.App.Composition;

/// <summary>Links: the book of links between cards and the chains panel that shows them.</summary>
public sealed class LinksModule(StartupState startup)
{
    /// <summary>Registers the links' objects.</summary>
    public void Register(IServiceCollection services)
    {
        // Sessions report on links from the MCP server's threads, so a change made off the UI thread
        // redraws the board. The board's own changes already refresh it.
        services.AddSingleton(provider => new LinkBook(
            new LinkStateStore(startup.Files.Claim("links.json"),
                provider.GetRequiredService<StoreHealth>()),
            new SystemClock())
        {
            CurrentPieceOf = provider.GetRequiredService<ShellViewModel>().CurrentPieceOf,
        });
        services.AddSingleton(provider =>
        {
            ShellViewModel shell = provider.GetRequiredService<ShellViewModel>();
            SettingsStore settings = provider.GetRequiredService<SettingsStore>();

            return new ChainsViewModel(
                provider.GetRequiredService<LinkBook>(),
                () => [.. shell.Board.Cards],
                () => settings.Read().BriefFolderName,
                shell.Refresh,
                key => shell.ShowCardLinksCommand.Execute(shell.Board.Card(key)));
        });
    }

    /// <summary>Gives the shell its chains panel, its store notice and its snapshots, and the chains what they ask of the shell.</summary>
    public void Wire(IServiceProvider services)
    {
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();
        services.GetRequiredService<LinkBook>();
        BoardSnapshotSource snapshots = services.GetRequiredService<BoardSnapshotSource>();
        ChainsViewModel chains = services.GetRequiredService<ChainsViewModel>();

        shell.Chains = chains;
        chains.FollowBoard(shell.Board);
        services.GetRequiredService<StoreHealthViewModel>();
        shell.Settings.Snapshots = new SnapshotsViewModel(startup.Snapshots!, startup.Confirm, () => startup.Restart(shell));

        if (startup.Restored is not null)
        {
            shell.Warn(startup.Restored);
        }

        shell.Snapshots = snapshots;
        chains.ReportArrived = shell.Say;
        chains.FocusCard = key => shell.FocusCardCommand.Execute(shell.Board.Card(key));
        chains.WaitingForYou.Actions = new WaitingQuestionActions((key, given) => shell.AnswerQuestion(key, given),
            key => shell.FocusCardCommand.Execute(shell.Board.Card(key)), key => NotAQuestion(shell, key), new CardJump(shell).To);
        chains.ReportConfirmed = shell.ReportConfirmed;
        ReportDesk reports = new(DeskShell(shell, chains, services.GetRequiredService<Theseus.Model.Markdown.DiagramCheck>(), services.GetRequiredService<TestRunBook>()),
            new SentBackBook(startup.Files.Claim("sent-back.json"), startup.Files.Claim("sent-back.history.jsonl"), services.GetRequiredService<StoreHealth>()))
        {
            Notes = new PassageNoteBook(startup.Files.Claim("passage-notes.json"), services.GetRequiredService<StoreHealth>()),
            AskReason = asked => new ReasonWindow(asked) { Owner = startup.ActiveWindow }.Ask(),
        };
        reports.Show = model => new ReportWindow(model) { Owner = startup.MainWindow }.Show();
        reports.Overviews = OverviewDeskFor(services, shell);
        reports.Overviews.Busy = shell.BusyLine.Begin;
        shell.Reports = reports;
        chains.OpenReport = reports.Open;
        chains.SpecsSentBack = reports.SpecsSentBack;
        chains.Decisions = chains.Decisions with
        {
            AskReason = asked => reports.AskReason(asked),
            AskForReport = new AskForReport(shell).Of,
            SendBack = (id, reason) => _ = reports.SendBackUnread(id, reason),
        };
        chains.IsOwnersToAccept = reports.IsOwnersToAccept;
        chains.SentBackOf = reports.SentBackLine;
        chains.ProjectTitle = shell.ProjectTitle;
        chains.StartAsked = key => shell.StartRequests.Pending.Any(request => string.Equals(request.CardKey, key, StringComparison.OrdinalIgnoreCase));
        chains.Settings = services.GetRequiredService<SettingsStore>();
    }

    private OverviewDesk OverviewDeskFor(IServiceProvider services, ShellViewModel shell)
    {
        SettingsStore settings = services.GetRequiredService<SettingsStore>();
        Theseus.Infrastructure.Platform.Edge.EdgePdfPrinting printing = new(Path.Combine(startup.DataDirectory, "pdf"),
            new Theseus.Infrastructure.Platform.Edge.EdgeExecutable().Find, TimeSpan.FromSeconds(120));
        OverviewDesk desk = new(new OverviewReport(new Theseus.Infrastructure.Persistence.Projects.OverviewRecordFiles()),
            new OverviewPdf(services.GetRequiredService<Theseus.Model.Markdown.IDiagramDrawing>(), printing),
            name => settings.Read().ProjectRunStates.ContainsKey(name), () => DateTimeOffset.Now)
        {
            Show = model => new ReportWindow(model) { Owner = startup.MainWindow }.Show(),
            OpenFile = shell.OpenFile,
            Notice = shell.Say,
        };

        return desk;
    }

    private static ReportDeskShell DeskShell(ShellViewModel shell, ChainsViewModel chains, Theseus.Model.Markdown.DiagramCheck diagrams, TestRunBook runs) => new()
    {
        DiagramFaultsIn = async text =>
        {
            using BusyScope busy = shell.BusyLine.Begin("Checking a report's diagrams…");

            return await diagrams.FaultsInAsync(text, CancellationToken.None);
        },
        Links = () => chains.AllLinks,
        OpenFile = shell.OpenFile,
        Notice = shell.Say,
        TitleOf = key => shell.Board.Card(key)?.Title ?? key,
        AcceptBetweenSteps = chains.AcceptBetweenSteps,
        Confirm = chains.Confirm,
        Reject = chains.Reject,
        ChangeProject = shell.ChangeProjectFromTool,
        InBackground = shell.InBackground,
        PieceEvents = () => shell.PieceEvents,
        Now = () => DateTimeOffset.UtcNow,
        CardOfPiece = (project, slug) => shell.ProjectReadingOf(project)?.File?.Workstreams
            .LastOrDefault(row => string.Equals(row.Slug, slug, StringComparison.OrdinalIgnoreCase))?.Workstream,
        LogFor = shell.LogFor,
        Deliver = shell.Deliver,
        ChecksSummaryOf = shell.ChecksSummaryOf,
        CheckStepOf = key => shell.Board.Card(key) is { } card ? shell.CheckStepOf(card.Workstream) : null,
        ChecksConverged = key => shell.Board.Card(key) is { } card && shell.CheckStepOf(card.Workstream) is { } step
                                 && shell.CheckRecords.Of(step.RecordsFolder).Read().IsConverged,
        ChecksUnsettled = key => shell.Board.Card(key) is { } card && shell.CheckStepOf(card.Workstream) is { } step
            ? shell.CheckRecords.Of(step.RecordsFolder).Read().Unsettled : null,
        ChecksRecorded = key => shell.Board.Card(key) is { } card && shell.CheckStepOf(card.Workstream) is { } step
            ? shell.CheckRecords.Of(step.RecordsFolder).Read().RecordedBesideReported : null,
        RunsOf = runs.Of,
        MemberOf = shell.MemberOf,
        ReadingOf = shell.ProjectReadingOf,
        IsRunning = key => shell.Started(key) && shell.Board.Card(key)?.Run.IsStopping != true,
        RoleOf = key => shell.Board.Card(key)?.Workstream.Role ?? WorkstreamRole.None,
    };

    private static void NotAQuestion(ShellViewModel shell, string key)
    {
        if (shell.Board.Card(key)?.Workstream.LastSessionId is { } session)
        {
            shell.Questions.ClearGuess(session);
            shell.RefreshInBackground();
        }
    }
}
