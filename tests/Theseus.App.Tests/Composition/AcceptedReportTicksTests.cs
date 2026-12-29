using System.IO;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Theseus.App.Composition;
using Theseus.App.ViewModels;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Composition;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class AcceptedReportTicksTests
{
    private const string Project = "shop";

    private string _root = string.Empty;
    private TestProjectsFolder _projects = null!;
    private ShellFixture _fixture = null!;

    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("theseus-accepted-report-").FullName;
        _projects = TestProjectsFolder.Create();
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();

        try
        {
            _projects.Dispose();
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
        StartupState startup = TemporaryStartup.Over(_root);
        ShellViewModel shell = _fixture.Shell;

        // The app's own shell reads this machine's Claude Code sessions and attaches to their consoles.
        IServiceCollection registered = new TheseusComposition(startup).Services().AddSingleton(shell);
        await using ServiceProvider services = registered.BuildServiceProvider();
        new LinksModule(startup).Wire(services);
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

    private void PumpUntil(Func<bool> done, string otherwise)
    {
        Assert.That(() =>
        {
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            _fixture.Dispatcher.RunAll();

            return done();
        }, Is.True.After(10000, 10), otherwise);
    }
}
