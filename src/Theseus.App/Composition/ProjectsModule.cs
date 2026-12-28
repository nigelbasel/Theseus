using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Theseus.Infrastructure.Persistence.Projects;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Persistence;
using Theseus.Model.Settings;

namespace Theseus.App.Composition;

/// <summary>Projects: the stages sessions report, and every card's time and events kept against the piece of work it serves.</summary>
public sealed class ProjectsModule(StartupState startup)
{
    // Not as Theseus starts: the owner sees the board as it was left before anything is cleared from it.
    private static readonly TimeSpan FirstLookAfter = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan LookEvery = TimeSpan.FromMinutes(5);

    /// <summary>Registers the projects' objects.</summary>
    public void Register(IServiceCollection services)
    {
        string copies = Path.Combine(startup.Files.Directory, "projects");
        services.AddSingleton<Theseus.Model.Projects.IProjectRepository>(provider =>
            new ProjectDocumentRepository(startup.Files, provider.GetRequiredService<StoreHealth>()));
        services.AddSingleton<Theseus.Model.Projects.IProjectImport>(_ => new ProjectFileImport(copies, () => DateTimeOffset.UtcNow));
        services.AddSingleton<Theseus.Model.Projects.IProjectExport>(_ => new ProjectFileExport(copies, () => DateTimeOffset.UtcNow));
        services.AddSingleton<ProjectIntake>();
        services.AddSingleton<Theseus.Model.Projects.IProjectReadings>(provider => new StoredProjects(
            provider.GetRequiredService<Theseus.Model.Projects.IProjectRepository>(), provider.GetRequiredService<ProjectIntake>(),
            provider.GetRequiredService<Theseus.Model.Projects.IProjectExport>(), () => DateTimeOffset.UtcNow));
        services.AddSingleton<Theseus.Model.Projects.IProjectFolderEvents>(_ =>
            new ProjectFolderWatcher(TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1.5)));
        services.AddSingleton(provider => new Theseus.Model.Projects.StageReportBook(
            startup.Files.Claim("stage-skips.json"), provider.GetRequiredService<StoreHealth>()));
        services.AddSingleton(provider =>
        {
            ShellViewModel shell = provider.GetRequiredService<ShellViewModel>();

            return new Theseus.Model.Projects.PieceEvents(
                new JsonLinesLog<Theseus.Model.Projects.PieceEvent>(startup.Files.Claim("piece-events.jsonl")),
                shell.PieceIds, shell.MemberOf, cardKey => PieceOf(provider, cardKey), () => DateTimeOffset.UtcNow);
        });
    }

    /// <summary>
    /// 7.3: every card's time goes to the piece it was spent on. A card's piece is found from the board as it stands;
    /// what the owner and sessions do to a piece is kept with its time and who did it.
    /// </summary>
    public string? PieceOf(IServiceProvider services, string cardKey)
    {
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();

        return services.GetRequiredService<BoardSnapshotSource>().Current.Card(cardKey)?.Workstream is { } card
            ? shell.PieceIds.IdOf(card, shell.MemberOf, services.GetRequiredService<LinkBook>().Active)
            : null;
    }

    public void ReadStores(IServiceProvider services) => services.GetRequiredService<Theseus.Model.Projects.StageReportBook>();

    /// <summary>Gives the shell the stage reports and piece events, and forgets a card's stage when it is launched.</summary>
    public void Wire(IServiceProvider services)
    {
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();
        Theseus.Model.Projects.StageReportBook stageReports = services.GetRequiredService<Theseus.Model.Projects.StageReportBook>();

        shell.StageReports = stageReports.Reports;
        stageReports.Changed += (_, _) => startup.Dispatcher.BeginInvoke(shell.RefreshInBackground);

        shell.PieceEvents = services.GetRequiredService<Theseus.Model.Projects.PieceEvents>();

        if (startup.Launcher is not null)
        {
            startup.Launcher.LaunchedCard = stageReports.Forget;
        }

        ProjectWatchShell watched = Watched(services, shell);
        MergedWorkClearUp clearUp = new MergedWorkClearUp(watched);
        UnattendedWork unattended = new UnattendedWork(watched);
        startup.ProjectLooks = new Timer(_ => startup.Dispatcher.BeginInvoke(() =>
        {
            unattended.Look();
            _ = clearUp.Look();
        }), null, FirstLookAfter, LookEvery);
    }

    private ProjectWatchShell Watched(IServiceProvider services, ShellViewModel shell)
    {
        BoardSnapshotSource snapshots = services.GetRequiredService<BoardSnapshotSource>();
        SettingsStore settings = services.GetRequiredService<SettingsStore>();

        return new ProjectWatchShell
        {
            Stores = services.GetRequiredService<ShellStores>(),
            Cards = () => snapshots.Current.Cards,
            IsArchiveShown = () => shell.Board.ShowArchived || snapshots.Current.ShowsArchive,
            RequestOf = key => snapshots.Current.Card(key)?.Workstream is { } card && shell.MemberOf(key) is { } member
                ? shell.WorktreeRequestFor(card with { Project = member.Project, Slug = member.Slug }) : null,
            Grants = () => settings.Read().ProjectBranchRules,
            Projects = () => (startup.Launcher?.ReadableProjects?.Invoke() ?? new HashSet<string>())
                .Select(project => shell.ProjectReadingOf(project)?.File).OfType<Theseus.Model.Projects.ProjectFile>(),
            LeadOfProject = file => Theseus.Model.Projects.ProjectLead.KeyOf(file, settings.Read().ProjectLeads),
            IsHeld = key => snapshots.Current.Card(key)?.Workstream is not { } card || new Theseus.Model.Projects.HeldCard(settings.Read())
                .HoldsWaitsOf(card with { Project = shell.MemberOf(key)?.Project }),
            Links = () => services.GetRequiredService<LinkBook>().All,
            IsRunning = shell.Started,
            LeadOf = shell.CheckCards.LeadOf,
            TellLead = (card, text) => shell.CheckCards.TellLead(card, text),
            OffThread = shell.InBackground,
            Git = shell.Git,
            Now = () => DateTimeOffset.UtcNow,
        };
    }
}
