using System.Diagnostics;
using System.Windows.Input;
using Theseus.App.ViewModels;
using Theseus.Model.Links;
using Theseus.Model.Persistence;
using Theseus.Model.Proposals;
using Theseus.Model.Settings;
using Theseus.Tests.Duties;
using Theseus.ViewModels.Primitives;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// A press that saves gives the window back while another program holds the file: the change is kept and shown at once, and
/// written in the background, named on the busy line.
/// </summary>
[TestFixture]
[NonParallelizable]
public class PressesSaveOffTheWindowTests
{
    private const int Presses = 3;
    private static readonly TimeSpan Budget = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(20);
    private static readonly DateTimeOffset Nine = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    private string _directory = null!;
    private BusyLineViewModel _line = null!;
    private SavesOffWindow _offWindow = null!;

    private string LinksFile => Path.Combine(_directory, "links.json");

    [SetUp]
    public void SetUp()
    {
        int window = Environment.CurrentManagedThreadId;
        _directory = Directory.CreateTempSubdirectory("theseus-saves-").FullName;
        _line = new BusyLineViewModel();
        _offWindow = new SavesOffWindow(() => Environment.CurrentManagedThreadId == window, _line.Work);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    [TestCase("Not needed", false)]
    [TestCase("Accept without a report", true)]
    public void ALostReportsPress_ReturnsWithinItsBudget_WhileTheWriteIsHeldUp(string press, bool isActive)
    {
        LinkBook book = Linked();
        LinkDecisions decisions = Chains(book).Decisions with { AskReason = _ => "it is in the pull request" };
        List<LostReportViewModel> rows = [.. ReportBacks(book).Select(link => new LostReportViewModel(link, "Spike", null, decisions, _ => { }))];

        TimeSpan fastest = Held(LinksFile, "Saving the links…", rows.Select(row => press == "Not needed" ? row.NotNeededCommand : row.AcceptWithoutReportCommand),
            () => Assert.That(ReportBacks(book).Count(link => link.IsActive == isActive && link.History.Count == 1), Is.EqualTo(Presses), "shown at once"));

        Assert.Multiple(() =>
        {
            Assert.That(fastest, Is.LessThan(Budget));
            Assert.That(ReportBacks(Reopened()).Count(link => link.IsActive == isActive && link.History.Count == 1), Is.EqualTo(Presses), "and written");
        });
    }

    [Test]
    public void ALinksPress_ReturnsWithinItsBudget_WhileTheWriteIsHeldUp()
    {
        LinkBook book = Linked();
        LinkDecisions decisions = Chains(book).Decisions with { AskReason = _ => "the work was dropped" };
        IEnumerable<ICommand> presses = ReportBacks(book).Select(link => new RelatedLinkViewModel(link, "", LinkState.Waiting, decisions, _ => null,
            link.From, link.From, new Command(_ => { }), _ => { }).NotNeededCommand);

        TimeSpan fastest = Held(LinksFile, "Saving the links…", presses,
            () => Assert.That(ReportBacks(book).Count(link => link.IsActive), Is.Zero, "shown at once"));

        Assert.That((fastest < Budget, ReportBacks(Reopened()).Count(link => link.IsActive)), Is.EqualTo((true, 0)));
    }

    [Test]
    public void APressRefused_SaysWhy_AndSavesNothing()
    {
        LinkBook book = Linked();
        LostReportViewModel lost = new(ReportBacks(book)[0], "Spike", null, Chains(book).Decisions with { AskReason = _ => "the work was dropped" }, _ => { });

        lost.NotNeededCommand.Execute(null);
        SpinWait.SpinUntil(() => !_line.IsBusy, TimeLimit);
        string first = lost.Refusal;
        lost.NotNeededCommand.Execute(null);

        Assert.That((first, lost.Refusal, _line.IsBusy), Is.EqualTo((string.Empty, "That link no longer exists.", false)));
    }

    [Test]
    public void TurningAProposalDown_ReturnsWithinItsBudget_WhileTheWriteIsHeldUp()
    {
        string file = Path.Combine(_directory, "proposals.json");
        ProposalBook book = new(new ProposalStateStore(file), new DutyTestClock(Nine));
        string[] ids = [.. Enumerable.Range(0, Presses).Select(each => book.Propose("lead", "session", Request($"Spike {each}"), new ProposalCheckResult(null, [])).Proposal!.Id)];
        _offWindow.Take(book.Saves, "Saving the proposals…");

        TimeSpan fastest = Held(file, "Saving the proposals…", ids.Select(id => new Command(_ => book.Reject(id, "Not now."))),
            () => Assert.That(book.Pending, Is.Empty));

        Assert.That((fastest < Budget, new ProposalBook(new ProposalStateStore(file), new DutyTestClock(Nine)).Pending.Count), Is.EqualTo((true, 0)));
    }

    [Test]
    public void ShowingArchivedCards_ReturnsWithinItsBudget_WhileThePreferencesCannotBeWritten()
    {
        string file = Path.Combine(_directory, "settings.json");
        SettingsDocument document = new(file);
        document.Update(settings => settings with { PlanDirectory = _directory });
        _offWindow.Take(document.Saves, "Saving your preferences…");
        BoardViewModel board = new(new PlanStore(_directory), new BoardStore(Path.Combine(_directory, "board.json")), new SettingsStore(document));
        board.Refresh();

        TimeSpan fastest = Held(file, "Saving your preferences…",
            new[] { true, false, true }.Select(isShown => new Command(_ => board.ShowArchived = isShown)), () => Assert.That(board.ShowArchived, Is.True));

        Assert.That((fastest < Budget, new SettingsDocument(file).Current.ShowArchived), Is.EqualTo((true, true)));
    }

    [Test]
    public void APressWhoseSaveFails_IsNamedInTheBoardsNotice_UntilItIsSaved()
    {
        StoreHealth health = new();
        StoreHealthViewModel notice = new(health, update => update(), (_, _, _) => false, () => { }, _ => { });
        LinkBook book = Linked(health);
        LostReportViewModel lost = new(ReportBacks(book)[0], "Spike", null, Chains(book).Decisions with { AskReason = _ => "the work was dropped" }, _ => { });
        (bool IsShown, string Summary) failed;

        using (new FileStream(LinksFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            lost.NotNeededCommand.Execute(null);
            SpinWait.SpinUntil(() => !_line.IsBusy, TimeLimit);
            failed = (notice.IsShown, notice.Summary);
        }

        Assert.That((failed.IsShown, ReportBacks(book)[0].IsActive), Is.EqualTo((true, false)), "the change still stands");
        Assert.That(failed.Summary, Does.Contain("could not save the links between cards"));
        Assert.That(() => notice.IsShown, Is.False.After(8000, 50));
        Assert.That(ReportBacks(Reopened())[0].IsActive, Is.False);
    }

    private static ProposalRequest Request(string title) => new(title, @"C:\briefs\BRIEF.md", false, null, "Findings.", [], null);

    private LinkBook Linked(StoreHealth? health = null)
    {
        LinkBook book = Reopened(health);

        for (int each = 0; each < Presses; each++)
        {
            book.Add(LinkKind.HandsOver, "lead", $"spike-{each}");
            book.Add(LinkKind.ReportsBack, $"spike-{each}", "lead", output: $"spike-{each}.md");
        }

        _offWindow.Take(book.Saves, "Saving the links…");

        return book;
    }

    private LinkBook Reopened(StoreHealth? health = null) => new(new LinkStateStore(LinksFile, health), new DutyTestClock(Nine));

    private static ChainsViewModel Chains(LinkBook book) => new(book, () => [], () => BriefFolder.DefaultName, () => { }, _ => { });

    private static List<Link> ReportBacks(LinkBook book) => [.. book.All.Where(link => link.Kind == LinkKind.ReportsBack)];

    /// <summary>Presses each in turn while the file is held, and lets go of it only afterwards; the fastest press.</summary>
    private TimeSpan Held(string file, string what, IEnumerable<ICommand> presses, Action whileHeld)
    {
        List<TimeSpan> took = [];

        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            foreach (ICommand press in presses)
            {
                Stopwatch held = Stopwatch.StartNew();
                press.Execute(null);
                took.Add(held.Elapsed);
            }

            whileHeld();
            Assert.That(_line.Text, Does.StartWith(what));
        }

        Assert.That(SpinWait.SpinUntil(() => !_line.IsBusy, TimeLimit), Is.True, "the saves end");

        return took.Min();
    }
}
