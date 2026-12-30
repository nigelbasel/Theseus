using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>What a report is shown with is read in the background, and its window opens once it has been.</summary>
[TestFixture]
public class ReportOpensInBackgroundTests
{
    private const string LinkId = "lk-first";
    private static readonly DateTimeOffset Nine = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private readonly Queue<(Func<Action> Read, TaskCompletionSource Applied)> _waiting = [];
    private readonly List<string> _notices = [];
    private readonly List<ReportWindowViewModel> _shown = [];
    private string _folder = null!;
    private int _checksRead;
    private bool _checksAreHeld;

    [SetUp]
    public void SetUp()
    {
        _waiting.Clear();
        _notices.Clear();
        _shown.Clear();
        (_checksRead, _checksAreHeld) = (0, false);
        _folder = Directory.CreateTempSubdirectory("theseus-report").FullName;
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void OpeningAReport_ReadsNothing_UntilItsTurnInTheBackground()
    {
        Desk().Open(LinkId);
        (int Read, int Shown) atThePress = (_checksRead, _shown.Count);
        LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(atThePress, Is.EqualTo((0, 0)));
            Assert.That(_checksRead, Is.Positive);
            Assert.That(_shown, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void OpeningAReport_Twice_ShowsItOnce()
    {
        ReportDesk desk = Desk();
        desk.Open(LinkId);
        desk.Open(LinkId);
        LandAll();

        Assert.That(_shown, Has.Count.EqualTo(1));
    }

    [Test]
    public void AReportWhoseChecksCannotBeRead_SaysSo_AndCanBeOpenedAgain()
    {
        ReportDesk desk = Desk();
        _checksAreHeld = true;
        desk.Open(LinkId);
        LandAll();
        _checksAreHeld = false;
        desk.Open(LinkId);
        LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(_notices.Single(), Does.Contain("first's report could not be opened").And.Contain("held by another program"));
            Assert.That(_shown, Has.Count.EqualTo(1));
        });
    }

    private void LandAll()
    {
        while (_waiting.TryDequeue(out (Func<Action> Read, TaskCompletionSource Applied) one))
        {
            one.Read()();
            one.Applied.SetResult();
        }
    }

    private ReportDesk Desk() => new(new ReportDeskShell
    {
        Links = () => [new Link(LinkId, LinkKind.ReportsBack, "first", "lead", Nine, "board",
            LatestReport: new LinkReport(Nine, "session", Path.Combine(_folder, "REPORT.md"), "Done.", "done"))],
        OpenFile = _ => { },
        Notice = _notices.Add,
        TitleOf = key => key,
        AcceptBetweenSteps = _ => null,
        Confirm = _ => null,
        Reject = (_, _) => null,
        ChangeProject = (_, _) => { },
        InBackground = (_, read) =>
        {
            TaskCompletionSource applied = new();
            _waiting.Enqueue((read, applied));

            return applied.Task;
        },
        PieceEvents = () => null,
        Now = () => Nine,
        CardOfPiece = (_, slug) => slug,
        LogFor = (_, _) => { },
        Deliver = (_, _) => string.Empty,
        ChecksSummaryOf = _ => null,
        ChecksRecorded = _ =>
        {
            _checksRead++;

            return _checksAreHeld ? throw new IOException("held by another program") : "Recorded.";
        },
        CheckStepOf = _ => null,
        ChecksConverged = _ => false,
        MemberOf = _ => null,
        ReadingOf = _ => null,
        IsRunning = _ => false,
        RoleOf = _ => WorkstreamRole.None,
    }, new SentBackBook(Path.Combine(_folder, "sent-back.json"), Path.Combine(_folder, "sent-back.history.jsonl")))
    {
        Show = _shown.Add,
    };
}
