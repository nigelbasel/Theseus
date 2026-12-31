using Theseus.App.ViewModels;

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
        TaskCompletionSource<string> saved = new();
        ReportWindowViewModel window = new(new ReportToRead(string.Empty, "Widget: overview report", "OVERVIEW.md", OverviewDesk.FootLine, []), _ => null,
            (_, _) => new SendBackOutcome(null, string.Empty), _ => { })
        {
            Work = Shell.BusyLine.Work,
            SaveAsPdf = () => saved.Task,
        };
        await window.LoadAsync(_ => "# Widget: project overview\n");
        Task press = window.SaveAsPdfCommand.ExecuteAsync(null);
        string whileSaving = Shell.BusyLine.Text;
        saved.SetResult("OVERVIEW.pdf");
        await press;

        Assert.That((whileSaving, Shell.BusyLine.IsBusy), Is.EqualTo(("Saving Widget: overview report as PDF…", false)));
    }
}
