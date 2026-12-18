using Theseus.App.ViewModels;
using Theseus.Model.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>The Measures tab: what it says of a project's steps, read in the background, and its export.</summary>
[TestFixture]
public class MeasuresViewModelTests
{
    private static readonly DateTimeOffset Friday = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
    private string _folder = string.Empty;

    [SetUp]
    public void SetUp() => _folder = Directory.CreateTempSubdirectory("measures").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    private static CheckPass Pass(int number, int failed, params FindingKind[] findings) =>
        new(number, new ReviewHalf("r", "abc", [.. findings.Select((kind, index) => new CheckFinding($"{number}.{index}", kind, "Fix it."))], [], "", Friday),
            new TestsHalf("t", "abc", 10, failed, "", [], Friday));

    private static PieceOfWork Piece(string name, params CheckPass[] passes) =>
        new(name, name, name, "1.1", "An objective", PipelineKind.Feature, null, false, [])
        {
            Title = name,
            IsCurrentPiece = true,
            Checks = new CheckHistory(passes),
        };

    private static IReadOnlyList<SentBack> NothingSentBack() => [];

    private static async Task<MeasuresViewModel> Read(IReadOnlyList<PieceOfWork> pieces, params SentBack[] sentBack)
    {
        MeasuresViewModel measures = new("theseus");
        await measures.ReadAsync(pieces, () => sentBack);

        return measures;
    }

    [Test]
    public async Task TheTab_SaysHowTheProjectIsDoing_InOneLine_AndByKind()
    {
        MeasuresViewModel measures = await Read([Piece("build", Pass(1, 2, FindingKind.Tests), Pass(2, 0)), Piece("slow", Pass(1, 0, FindingKind.Naming)), Piece("later")],
            new SentBack("build", "report", "no diagrams", Friday));

        Assert.That(measures.Summary, Is.EqualTo("1 of 2 steps checked came right, in 2.0 passes on average · 2 review findings · 2 failures · sent back 1 time"));
        Assert.That(measures.Findings, Is.EqualTo("Review findings by kind, 2: tests 1, naming 1"));
        Assert.That(measures.LeftOut, Is.EqualTo("1 step is left out: Theseus has not checked it, and you have not sent it back."));
    }

    [Test]
    public async Task AStepOnlySentBack_DoesNotCountAgainstThoseThatCameRight()
    {
        MeasuresViewModel measures = await Read([Piece("build", Pass(1, 0)), Piece("spec")], new SentBack("spec", "spec", "split it", Friday));

        Assert.That(measures.Summary, Does.StartWith("1 of 1 step checked came right"));
    }

    [Test]
    public async Task AGoodReadingAfterAFailedOne_TakesAwayTheFailure()
    {
        PieceOfWork[] pieces = [Piece("build", Pass(1, 0))];
        MeasuresViewModel measures = await Read(pieces);
        await measures.ReadAsync(pieces, () => throw new IOException("the history is locked"));
        string failed = measures.Notice;

        await measures.ReadAsync(pieces, () => []);

        Assert.That(failed, Does.Contain("the history is locked"));
        Assert.That(measures.Notice, Is.Empty);
    }

    [Test]
    public async Task EachStep_HasARow_AndEachWeek()
    {
        MeasuresViewModel measures = await Read([Piece("build", Pass(1, 2, FindingKind.Tests), Pass(2, 0)), Piece("slow", Pass(1, 0, FindingKind.Naming))],
            new SentBack("build", "report", "no diagrams", Friday));

        Assert.That(measures.Steps.Select(row => (row.Step, row.Passes, row.Findings, row.Failures, row.SentBack)), Is.EqualTo(new[]
        {
            ("1.1 build", "2", "1: tests 1", "2, 0", "1: report, no diagrams"), ("1.1 slow", "not yet, after 1", "1: naming 1", "0", "0"),
        }));
        Assert.That(measures.Weeks.Select(row => (row.Week, row.CameRight, row.Passes, row.Findings, row.Failures, row.SentBack)),
            Is.EqualTo(new[] { ("30 Nov 2026", "1", "2.0", "2", "2", "1") }));
    }

    [Test]
    public async Task AProjectWithNothingToMeasure_SaysSo_AndOffersNoExport()
    {
        MeasuresViewModel measures = await Read([Piece("later")]);

        Assert.That(measures.Summary, Is.EqualTo("No step has been reviewed and tested, or sent back, yet."));
        Assert.That(measures.ExportCommand.CanExecute(null), Is.False);
    }

    [Test]
    public async Task WhileItIsBeingRead_TheTabSaysSo_AndTheReadIsOffTheCallersThread()
    {
        MeasuresViewModel measures = new("theseus");
        using ManualResetEventSlim go = new();
        int caller = Environment.CurrentManagedThreadId;
        int reader = caller;

        Task reading = measures.ReadAsync([Piece("build", Pass(1, 0))], () =>
        {
            reader = Environment.CurrentManagedThreadId;
            go.Wait(TimeSpan.FromSeconds(10));

            return [];
        });
        string during = measures.Notice;
        go.Set();
        await reading;

        Assert.That(during, Is.EqualTo("Working out the measures…"));
        Assert.That(reader, Is.Not.EqualTo(caller));
        Assert.That(measures.Notice, Is.Empty);
    }

    [Test]
    public async Task ARefreshThatChangesNothing_KeepsTheRows()
    {
        PieceOfWork[] pieces = [Piece("build", Pass(1, 0))];
        MeasuresViewModel measures = await Read(pieces);
        IReadOnlyList<MeasuresStepRow> before = measures.Steps;

        await measures.ReadAsync(pieces, NothingSentBack);

        Assert.That(measures.Steps, Is.SameAs(before), "a list told of again loses its scroll");
    }

    [Test]
    public async Task ExportCsv_WritesTheFileHeChose()
    {
        MeasuresViewModel measures = await Read([Piece("build", Pass(1, 0))]);
        string path = Path.Combine(_folder, "measures.csv");
        string? suggested = null;
        measures.AskSavePath = name =>
        {
            suggested = name;

            return path;
        };

        measures.ExportCommand.Execute(null);
        await measures.Exporting;

        Assert.That(suggested, Does.StartWith("theseus measures ").And.EndsWith(".csv"));
        Assert.That(File.ReadAllText(path), Does.StartWith("Record,Objective,Step,"));
        Assert.That(measures.Notice, Is.EqualTo($"Saved {path}"));
    }

    [Test]
    public async Task AnExportThatCannotBeWritten_SaysWhy()
    {
        MeasuresViewModel measures = await Read([Piece("build", Pass(1, 0))]);
        measures.AskSavePath = _ => _folder;

        measures.ExportCommand.Execute(null);
        await measures.Exporting;

        Assert.That(measures.Notice, Does.StartWith($"Could not save {_folder}: "));
    }

    [Test]
    public async Task AnExportCancelled_SavesNothing()
    {
        MeasuresViewModel measures = await Read([Piece("build", Pass(1, 0))]);
        measures.AskSavePath = _ => null;

        measures.ExportCommand.Execute(null);
        await measures.Exporting;

        Assert.That(measures.Notice, Is.Empty);
    }
}
