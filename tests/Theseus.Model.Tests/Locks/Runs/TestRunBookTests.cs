using Theseus.Model.Locks;

namespace Theseus.Tests.Locks.Runs;

/// <summary>The run book stays bounded: which tests ran is kept for the latest runs alone, and every run's figures are kept.</summary>
[TestFixture]
public class TestRunBookTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    private string _file = string.Empty;

    [SetUp]
    public void SetUp() => _file = Path.Combine(Path.GetTempPath(), $"theseus-run-book-{Guid.NewGuid():N}.jsonl");

    [TearDown]
    public void TearDown() => File.Delete(_file);

    [TestCase(false)]
    [TestCase(true)]
    public void OnlyTheLatestRuns_KeepWhichTestsRan(bool reopened)
    {
        TestRunBook book = new(_file);

        for (int number = 0; number < TestRunBook.RunsWithTests + 5; number++)
        {
            book.Record(Run(number));
        }

        IReadOnlyList<TestRun> runs = (reopened ? new TestRunBook(_file) : book).Of("tests");

        Assert.That(runs, Has.Count.EqualTo(TestRunBook.RunsWithTests + 5));
        Assert.That(runs.Count(run => run.Suites![0].Tests.Count > 0), Is.EqualTo(TestRunBook.RunsWithTests));
        Assert.That(runs[0].Suites![0].Tests, Is.Empty);
        Assert.That(runs[0].Executed, Is.EqualTo(1));
    }

    [Test]
    public void OpeningALongFile_WritesItShorter_AndLosesNoRun()
    {
        TestRunBook first = new(_file);

        for (int number = 0; number < TestRunBook.RunsWithTests + 50; number++)
        {
            first.Record(Run(number));
        }

        long before = new FileInfo(_file).Length;
        new TestRunBook(_file).Load();

        Assert.That(new FileInfo(_file).Length, Is.LessThan(before));
        Assert.That(new TestRunBook(_file).Of("tests"), Has.Count.EqualTo(TestRunBook.RunsWithTests + 50));
    }

    private static TestRun Run(int number) => new($"r{number}", "tests", "suite", "abc1234", false, "c", "c", Nine.AddSeconds(number))
    {
        EndedUtc = Nine.AddSeconds(number),
        ExitCode = 0,
        Suites = [new SuiteResult("shop.dll", 1, 0, 0, [], [new TestName($"Test{number}").Key])],
    };
}
