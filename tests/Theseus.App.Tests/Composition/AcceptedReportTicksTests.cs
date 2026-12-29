using System.IO;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Theseus.App.Composition;
using Theseus.App.ViewModels;
using Theseus.Model.Diagnostics;
using Theseus.Model.Links;
using Theseus.Model.Persistence;
using Theseus.Model.Projects;
using Theseus.Model.Settings;
using Theseus.Tests.Projects;

namespace Theseus.Tests.Composition;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class AcceptedReportTicksTests
{
    private const string Project = "shop";

    private string _root = string.Empty;
    private TestProjectsFolder _projects = null!;

    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("theseus-accepted-report-").FullName;
        _projects = TestProjectsFolder.Create();
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
    }

    [TearDown]
    public void TearDown()
    {
        _projects.Dispose();

        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Test]
    public async Task AcceptInTheReportWindow_TicksTheCriterionTheReportDelivered_WithTheReportAsItsEvidence()
    {
        _projects.Write($"{Project}/{ProjectFile.FileName}", TestProjectsFolder.ProjectText("Shop", body:
            "## Phase 1: Sell (Under way)\n\n### Objective 1.1: A till (Under way)\n- [ ] It opens.\n- [ ] It adds up.\n\n**Pipeline:** freeform\n"
            + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n| till | till | owner/till | shop |\n"));
        string document = _projects.Write($"{Project}/work/till/REPORT.md", "# Report\n\nDelivers: 1.1.2");
        StartupState startup = StartupOver(_root);
        await using ServiceProvider services = new TheseusComposition(startup).Services().BuildServiceProvider();
        SettingsStore settings = services.GetRequiredService<SettingsStore>();
        settings.Write(settings.Read() with { ProjectsFolder = _projects.Folder });
        new LinksModule(startup).Wire(services);
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();
        shell.Reconcile.Run();
        PumpUntil(() => shell.ProjectReadingOf(Project) is { IsReadable: true }, "the project never read");
        LinkBook book = services.GetRequiredService<LinkBook>();
        book.Add(LinkKind.HandsOver, "lead", "till");
        Link reportsBack = book.Add(LinkKind.ReportsBack, "till", "lead", output: document).Link!;
        book.Report("till", "session-1", [], document, "Done.", "done", [new ReportedCriterion("1.1", 2, "It adds up.", "A till")]);
        ReportWindowViewModel? window = null;
        shell.Reports!.Show = shown => window = shown;
        shell.Reports.Open(reportsBack.Id);
        PumpUntil(() => window is { CanAccept: true }, "Accept was never offered");
        Assert.That(Criteria(shell).Select(criterion => criterion.IsTicked), Is.All.False, "a report alone ticks nothing");

        window!.AcceptCommand.Execute(null);

        PumpUntil(() => Criteria(shell)[1].IsTicked, "accepting ticked nothing");
        Assert.That(Criteria(shell)[0].IsTicked, Is.False, "the report does not name it");
        Assert.That(Criteria(shell)[1].Evidence, Does.StartWith($"{document}, accepted "));
    }

    private static IReadOnlyList<ProjectCriterion> Criteria(ShellViewModel shell) =>
        shell.ProjectReadingOf(Project)!.File!.Objectives[0].Criteria;

    private static void PumpUntil(Func<bool> done, string otherwise)
    {
        Assert.That(() =>
        {
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

            return done();
        }, Is.True.After(10000, 10), otherwise);
    }

    private static StartupState StartupOver(string root)
    {
        StepLog stepLog = new((_, _) => { }, (_, _) => { });
        ShellFolders folders = new(root, root, Sub(root, "claude"), Path.Combine(root, "claude.json"), Sub(root, "stops"),
            Sub(root, "tells"), Sub(root, "questions"), Sub(root, "prompts"), Sub(root, "projects"), Sub(root, "holdouts"),
            Path.Combine(root, "claude-settings.json"));

        return new StartupState(null, Dispatcher.CurrentDispatcher, root, folders, new StepTimer(TimeProvider.System, stepLog), stepLog)
        {
            Current = TheseusSettings.Default with { PlanDirectory = Sub(root, "plans") },
            LauncherPath = Path.Combine(root, "Theseus.Launcher.exe"),
            Snapshots = new DataSnapshots(root),
        };
    }

    private static string Sub(string root, string name) => Directory.CreateDirectory(Path.Combine(root, name)).FullName;
}
