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
        services.AddSingleton(provider =>
        {
            LinkBook links = new(new LinkStateStore(startup.Files.Claim("links.json"), provider.GetRequiredService<StoreHealth>()), new SystemClock())
            {
                CurrentPieceOf = provider.GetRequiredService<ShellViewModel>().CurrentPieceOf,
            };
            startup.Files.Defer(links.Saves);

            return links;
        });
        services.AddSingleton(provider =>
        {
            SentBackBook sentBack = new(startup.Files.Claim("sent-back.json"), startup.Files.Claim("sent-back.history.jsonl"), provider.GetRequiredService<StoreHealth>());
            startup.Files.Defer(sentBack.Saves);
            startup.Files.Defer(sentBack.HistorySaves);

            return sentBack;
        });
        services.AddSingleton(provider =>
        {
            PassageNoteBook notes = new(startup.Files.Claim("passage-notes.json"), provider.GetRequiredService<StoreHealth>());
            startup.Files.Defer(notes.Saves);

            return notes;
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

    public void ReadStores(IServiceProvider services)
    {
        services.GetRequiredService<SentBackBook>().ReadAhead();
        services.GetRequiredService<PassageNoteBook>().ReadAhead();
        services.GetRequiredService<ShellStores>().ReadAhead();
    }

    /// <summary>Gives the shell its chains panel, its store notice and its snapshots, and the chains what they ask of the shell.</summary>
    public void Wire(IServiceProvider services)
    {
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();
        SavesOffWindow saves = new(startup.Dispatcher.CheckAccess, shell.BusyLine.Work);
        saves.Take(services.GetRequiredService<LinkBook>().Saves, "Saving the links…");
        BoardSnapshotSource snapshots = services.GetRequiredService<BoardSnapshotSource>();
        ChainsViewModel chains = services.GetRequiredService<ChainsViewModel>();

        shell.Chains = chains;
        chains.FollowBoard(shell.Board);
        services.GetRequiredService<StoreHealthViewModel>();
        shell.Settings.Snapshots = new SnapshotsViewModel(startup.Snapshots!, startup.Confirm, () => startup.Restart(shell), shell.InBackground, shell.Warn);

        if (startup.Restored is not null)
        {
            shell.Warn(startup.Restored);
        }

        shell.Snapshots = snapshots;
        chains.OpenFile = shell.OpenFile;
        chains.ReportArrived = shell.Say;
        chains.FocusCard = key => shell.FocusCardCommand.Execute(shell.Board.Card(key));
        chains.WaitingForYou.Actions = new WaitingQuestionActions((key, given) => shell.AnswerQuestion(key, given),
            key => shell.FocusCardCommand.Execute(shell.Board.Card(key)), key => NotAQuestion(shell, key), new CardJump(shell).To);
        chains.ReportConfirmed = shell.ReportConfirmed;
        SentBackBook sentBack = services.GetRequiredService<SentBackBook>();
        PassageNoteBook notes = services.GetRequiredService<PassageNoteBook>();
        saves.Take(sentBack.Saves, "Saving what you sent back…");
        saves.Take(sentBack.HistorySaves, "Saving what you sent back…");
        saves.Take(notes.Saves, "Saving your notes…");
        ReportDesk reports = new(new ReportDeskWiring(shell, chains, services.GetRequiredService<Theseus.Model.Markdown.DiagramCheck>(),
            services.GetRequiredService<TestRunBook>()).Shell(), sentBack)
        {
            Notes = notes,
            AskReason = asked => new ReasonWindow(asked) { Owner = startup.ActiveWindow }.Ask(),
        };
        reports.Show = model => new ReportWindow(model) { Owner = startup.MainWindow }.Show();
        reports.Overviews = OverviewDeskFor(services, shell);
        reports.Overviews.Work = shell.BusyLine.Work;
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

    private static void NotAQuestion(ShellViewModel shell, string key)
    {
        if (shell.Board.Card(key)?.Workstream.LastSessionId is { } session)
        {
            shell.Questions.ClearGuess(session);
            shell.RefreshInBackground();
        }
    }
}
