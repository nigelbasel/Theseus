using System.IO;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Theseus.App.Composition;
using Theseus.App.ViewModels;
using Theseus.Model.Attention;
using Theseus.Model.Diagnostics;
using Theseus.Model.Reporting.Time;
using Theseus.Model.Settings;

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
        DateTimeOffset start = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
        provider.GetRequiredService<AttentionLog>().Append(
            [.. new[] { "cache", "auth" }.SelectMany(card => new AttentionInterval[]
            {
                new(AttentionKind.Machine, card, start, start.AddHours(2)) { Session = card, Offset = "+00:00" },
                new(AttentionKind.Attended, card, start, start.AddHours(1)) { Offset = "+00:00" },
            })]);
        ShellViewModel shell = provider.GetRequiredService<ShellViewModel>();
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
        TimeTable table = new TimeQuery(new TimeFilter(range), [TimeDimension.Card], TimeMeasures.All).Run(shell.Figures.Records(range));
        TimeSpent cards = totals.ForCard("cache").Plus(totals.ForCard("auth"));

        Assert.Multiple(() =>
        {
            Assert.That(thread, Is.Not.EqualTo(window).And.Not.Zero);
            Assert.That(cards.MachineHours, Is.EqualTo(4).And.EqualTo(table.Total[TimeMeasure.Machine].Value));
            Assert.That(cards.AttendedHours, Is.EqualTo(2));
        });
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
