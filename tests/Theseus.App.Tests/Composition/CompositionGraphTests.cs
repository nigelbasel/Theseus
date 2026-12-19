using System.IO;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Theseus.App.Composition;
using Theseus.App.ViewModels;
using Theseus.Model.Attention;
using Theseus.Model.Diagnostics;
using Theseus.Model.Persistence;
using Theseus.Model.Projects;
using Theseus.Model.Reporting.Time;
using Theseus.Model.Settings;
using Theseus.Tests.Projects;

namespace Theseus.Tests.Composition;

/// <summary>
/// Every object the feature modules register can be built, so a missing registration fails here rather than when
/// Theseus starts (VSC-01). Built over a temporary folder, with no window, nothing started and no timer pumped.
/// </summary>
[Apartment(ApartmentState.STA)]
public sealed class CompositionGraphTests
{
    private string _root = string.Empty;

    [SetUp]
    public void CreateRoot()
    {
        _root = Path.Combine(Path.GetTempPath(), $"theseus-composition-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);

        // The shell goes on reading in the background after a test has ended. NUnit's own context ends the process when
        // told of it then; the window's takes it.
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
    }

    [TearDown]
    public void DeleteRoot()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Test]
    public async Task EveryRegisteredService_CanBeBuilt()
    {
        StartupState startup = StartupOver(_root);
        IServiceCollection services = new TheseusComposition(startup).Services();
        await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        List<string> failed = [];

        foreach (ServiceDescriptor descriptor in services)
        {
            try
            {
                if (provider.GetService(descriptor.ServiceType) is null)
                {
                    failed.Add($"{descriptor.ServiceType.Name}: null");
                }
            }
            catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
            {
                failed.Add($"{descriptor.ServiceType.Name}: {exception.Message}");
            }
        }

        Assert.That(failed, Is.Empty, "a second store over one data file is refused by DataFiles.Claim (CORE-16, RUN-18, VSC-09)");
        Assert.That(startup.Files.Claimed, Is.SupersetOf(new[] { "board.json", "settings.json", "run-ledger.jsonl", "runs.jsonl",
            "attention-gaps.jsonl", "attention-methods.jsonl", "links.json", "locks.json" }));
    }

    [Test]
    public void EachServiceType_IsRegisteredOnce()
    {
        IServiceCollection services = new TheseusComposition(StartupOver(_root)).Services();

        IEnumerable<string> twice = services.GroupBy(descriptor => descriptor.ServiceType)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key.Name);

        Assert.That(twice, Is.Empty, "A second registration silently replaces the first");
    }

    [Test]
    public async Task TheCardsTime_IsReadOffTheWindowsThread_AndAddsUpToTheTimeWindows()
    {
        StartupState startup = StartupOver(_root);
        await using ServiceProvider provider = new TheseusComposition(startup).Services().BuildServiceProvider();
        new TimeModule(startup, new ProjectsModule(startup)).WireTimeWindow(provider);
        ShellViewModel shell = provider.GetRequiredService<ShellViewModel>();
        shell.PieceIds.Update([ProjectFileReader.Read("atlas", TestProjectsFolder.ProjectText("Atlas", body: "## Phase 1: S (Under way)\n\n"
            + "### Objective 1.1: Built (Under way)\n- [ ] One.\n\n**Pipeline:** freeform\n| Workstream | Slug | Branch | Repos |\n"
            + "|---|---|---|---|\n| Cache | cache-spike | - | - |\n"))]);
        string? piece = shell.PieceIds.IdFor("atlas", "cache-spike");
        provider.GetRequiredService<JsonLinesLog<MethodBreak>>().Append(
            new MethodBreak(MethodBreaks.AllTimeRecorded, new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero), "test"));
        DateTimeOffset start = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
        provider.GetRequiredService<AttentionLog>().Append(
        [
            new(AttentionKind.Machine, "cache", start, start.AddHours(2)) { Session = "s1", Offset = "+00:00", Project = "atlas", PieceId = piece },
            new(AttentionKind.Attended, "cache", start, start.AddHours(1)) { Offset = "+00:00", Project = "atlas", PieceId = piece },
            new(AttentionKind.Machine, "auth", start, start.AddHours(4)) { Session = "s2", Offset = "+00:00", Project = "atlas" },
            new(AttentionKind.Attended, "auth", start.AddHours(1), start.AddHours(1.5)) { Offset = "+00:00", Project = "atlas" },
            new(AttentionKind.Machine, "tidy", start, start.AddHours(8)) { Session = "s3", Offset = "+00:00" },
        ]);
        Func<TimeTotals> addUp = shell.Figures.AddUp;
        int thread = 0;
        shell.Figures.AddUp = () =>
        {
            thread = Environment.CurrentManagedThreadId;

            return addUp();
        };
        int window = Environment.CurrentManagedThreadId;

        TimeTotals totals = await shell.Figures.OffThread(shell.Figures.AddUp).ConfigureAwait(false);

        TimeRange range = TimeRange.Custom(new DateOnly(2026, 12, 6), new DateOnly(2026, 12, 8));
        TimeTable table = new TimeQuery(new TimeFilter(range), [TimeDimension.Project], TimeMeasures.All).Run(shell.Time.Records(range));
        TimeRow atlas = table.Rows.Single(row => row.Label == "atlas");
        TimeSpent cards = totals.ForCard("cache").Plus(totals.ForCard("auth")).Plus(totals.ForCard("tidy"));
        TimeSpent pieces = totals.ForPiece("atlas", "cache-spike");
        TimeSpent onNoPiece = totals.NotOnAnyOf("atlas", ["cache-spike"]);

        Assert.Multiple(() =>
        {
            Assert.That(thread, Is.Not.EqualTo(window).And.Not.Zero);
            Assert.That((cards.AttendedHours, cards.MachineHours), Is.EqualTo((1.5, 14)));
            Assert.That(new double?[] { cards.AttendedHours, cards.MachineHours }, Is.EqualTo(Hours(table.Total)));
            Assert.That(new double?[] { totals.ForProject("atlas").AttendedHours, totals.ForProject("atlas").MachineHours }, Is.EqualTo(Hours(atlas)));
            Assert.That((pieces.AttendedHours, pieces.MachineHours), Is.EqualTo((1, 2)));
            Assert.That((onNoPiece.AttendedHours, onNoPiece.MachineHours), Is.EqualTo((0.5, 4)));
            Assert.That(pieces.Plus(onNoPiece), Is.EqualTo(totals.ForProject("atlas")));
        });
    }

    [Test]
    public async Task AReportFiled_CanTellHowItsCriteriaRead()
    {
        StartupState startup = StartupOver(_root);
        await using ServiceProvider provider = new TheseusComposition(startup).Services().BuildServiceProvider();
        new ServerModule(startup, new TimeModule(startup, new ProjectsModule(startup))).WireHandler(provider);

        Assert.That(provider.GetRequiredService<Theseus.Model.Mcp.McpHandler>().CriteriaNamedIn, Is.Not.Null);
    }

    [Test]
    public async Task TheTimeWindowsRecords_AreReadOffTheWindowsThread()
    {
        StartupState startup = StartupOver(_root);
        await using ServiceProvider provider = new TheseusComposition(startup).Services().BuildServiceProvider();
        new TimeModule(startup, new ProjectsModule(startup)).WireTimeWindow(provider);
        ShellViewModel shell = provider.GetRequiredService<ShellViewModel>();
        int window = Environment.CurrentManagedThreadId;
        int thread = 0;

        await shell.Time.OffThread(() =>
        {
            thread = Environment.CurrentManagedThreadId;

            return () => { };
        }).ConfigureAwait(false);

        Assert.That(thread, Is.Not.EqualTo(window).And.Not.Zero);
    }

    private static double?[] Hours(TimeRow row) => [row[TimeMeasure.Attended].Value, row[TimeMeasure.Machine].Value];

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
        };
    }

    private static string Sub(string root, string name) => Directory.CreateDirectory(Path.Combine(root, name)).FullName;
}
