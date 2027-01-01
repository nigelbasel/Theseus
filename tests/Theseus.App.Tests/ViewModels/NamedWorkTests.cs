using Theseus.App.ViewModels;
using Theseus.Model.Running;
using Theseus.Model.Updates;
using Theseus.Model.Usage;
using Theseus.ViewModels.Primitives;

namespace Theseus.Tests.ViewModels;

/// <summary>The busy line names each of these while it is under way, with the card it is for where there is one.</summary>
[TestFixture]
public class NamedWorkTests
{
    private const string Session = "11111111-1111-1111-1111-111111111111";
    private static readonly DateTimeOffset Now = new(2026, 3, 4, 9, 0, 0, TimeSpan.Zero);

    private readonly List<string> _said = [];
    private ShellFixture _fixture = null!;

    private ShellViewModel Shell => _fixture.Shell;

    private WorkstreamCardViewModel Card => Shell.Board.Card("one")!;

    [SetUp]
    public void SetUp()
    {
        _said.Clear();
        _fixture = new ShellFixture(Now);
        _fixture.Card("one", Session);
        _fixture.InstallHook();
        Shell.Refresh();
        Shell.BusyLine.PropertyChanged += (_, _) => _said.Add(Shell.BusyLine.Text);
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void StoppingACard()
    {
        _fixture.Live(Session, "busy", Now.AddMinutes(-5));
        Shell.Refresh();
        Shell.StopCardCommand.Execute(Card);

        Assert.That(_said, Has.Some.StartsWith($"Asking {Card.Title} to stop…"));
    }

    [Test]
    public void OpeningACardInATab()
    {
        Shell.CardStarts.OffThread = (_, open) => Task.FromResult(open());
        Shell.StartCardCommand.Execute(Card);

        Assert.That(_said, Has.Some.StartsWith($"Starting {Card.Title}…"));
    }

    [Test]
    public void ReadingWhatASessionReads()
    {
        Shell.Drawer.Show(Card);
        Shell.Instructions.OpenCommand.Execute(Shell.Drawer);

        Assert.That(_said, Has.Some.StartsWith($"Reading what a {Card.Title} session reads…"));
    }

    [Test]
    public async Task BuildingTheStandup()
    {
        Shell.Standup.Work = Shell.BusyLine.Work;
        await Shell.Standup.LoadAsync(new DateOnly(2026, 3, 3));

        Assert.That(_said, Has.Some.StartsWith("Building the standup for Tuesday 3 March…"));
    }

    [Test]
    public async Task SavingAReportAsPdf()
    {
        BusyLineViewModel line = new();
        TaskCompletionSource<string> saved = new();
        ReportWindowViewModel window = new(new ReportToRead(string.Empty, "Widget: overview report", "OVERVIEW.md", OverviewDesk.FootLine, []), _ => null,
            (_, _) => new SendBackOutcome(null, string.Empty), _ => { })
        {
            Work = line.Work,
            SaveAsPdf = () => saved.Task,
        };
        await window.LoadAsync(_ => "# Widget: project overview\n");
        Task press = window.SaveAsPdfCommand.ExecuteAsync(null);
        string whileSaving = line.Text;
        saved.SetResult("OVERVIEW.pdf");
        await press;

        Assert.That((whileSaving, line.IsBusy), Is.EqualTo(("Saving Widget: overview report as PDF…", false)));
    }

    [Test]
    public void OpeningACardThatRunsHeadless_InATab()
    {
        HeadlessRunner runner = new(new RunLedger(Path.Combine(_fixture.Folders.Data, "ledger.jsonl")), _fixture.Settings.Read, _fixture.Clock,
            (_, _, _) => throw new InvalidOperationException("no process is started"), Path.Combine(_fixture.Folders.Data, "runs"))
        {
            InBackground = _ => { },
        };
        (Shell.Headless, _fixture.Launcher.Headless) = (runner, runner);
        Shell.RunHeadlessCommand.Execute(Card);
        Shell.StartCardCommand.Execute(Card);
        Shell.OpenInTabCommand.Execute(Card);

        Assert.That(_said, Has.Some.StartsWith($"Opening {Card.Title} in a tab…"));
    }

    [Test]
    public async Task CheckingForANewVersion_OnARefresh()
    {
        BusyLineViewModel line = new();
        HeldFeed feed = new();
        UpdateViewModel updates = new(feed, "2026.10.28.20000", "unused", _ => { }) { BusyLine = line };
        Task<string> checking = updates.CheckForRefreshAsync();
        string text = line.Text;
        feed.Land();
        await checking;

        Assert.That((text, line.IsBusy), Is.EqualTo(("Checking for a new version of Theseus…", false)));
    }

    [Test]
    public void ReadingUsageWhenAsked_ButNotOnTheTimer()
    {
        BusyLineViewModel line = new();
        HeldUsage client = new();
        UsageViewModel usage = new(client, new UsagePollSchedule(_fixture.Clock), _fixture.Clock) { Work = line.Work };
        bool isNamedOnTheTimer = line.IsBusy;
        client.Land();
        _fixture.Clock.UtcNow = Now.AddHours(2);
        SpinWait.SpinUntil(() => usage.RefreshCommand.CanExecute(null), TimeSpan.FromSeconds(10));
        CommandPress? press = null;
        CommandPress.Pressed += Take;
        usage.RefreshCommand.Execute(null);
        CommandPress.Pressed -= Take;
        (string text, bool isUnderWay) = (line.Text, press!.IsUnderWay);
        client.Land();

        Assert.That((isNamedOnTheTimer, text, isUnderWay), Is.EqualTo((false, "Reading the account's usage…", true)));

        void Take(CommandPress pressed) => press = pressed;
    }

    private sealed class HeldFeed : IReleaseFeed
    {
        private readonly TaskCompletionSource<AvailableRelease?> _held = new();

        public Task<AvailableRelease?> LatestAsync(CancellationToken cancellationToken) => _held.Task;

        public Task<byte[]> DownloadAsync(Uri uri, CancellationToken cancellationToken) => throw new NotSupportedException();

        public void Land() => _held.SetResult(null);
    }

    private sealed class HeldUsage : IUsageClient
    {
        private TaskCompletionSource<UsageFetchResult> _held = new();

        public Task<UsageFetchResult> FetchAsync(CancellationToken cancellationToken) => (_held = new()).Task;

        public void Land() => _held.SetResult(UsageFetchResult.Ok(AccountUsage.None));
    }
}
