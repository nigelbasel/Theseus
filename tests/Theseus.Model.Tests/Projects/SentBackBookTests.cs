using Theseus.Model.Projects;

namespace Theseus.Tests.Projects;

/// <summary>A send-back shows on its card until the card reports again, and is kept across restarts.</summary>
[TestFixture]
public class SentBackBookTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);
    private string _folder = string.Empty;

    [SetUp]
    public void SetUp() => _folder = Directory.CreateTempSubdirectory("sent-back").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    private string StorePath => Path.Combine(_folder, "sent-back.json");

    [Test]
    public void ASendBack_IsShownOnItsCard_UntilTheCardReportsAgain()
    {
        SentBackBook book = new(StorePath);
        book.Add(new SentBack("build", "report", "the scenarios are another project's", Nine));

        Assert.That(new SentBackBook(StorePath).Of("BUILD")?.CardLine, Is.EqualTo("Sent back: the scenarios are another project's"),
            "kept across a restart, by card whatever its case");
        Assert.That(book.Answered("build"), Is.True);
        Assert.That(new SentBackBook(StorePath).Of("build"), Is.Null);
    }

    [Test]
    public void EverySendBack_StaysInTheHistory_AfterItIsAnswered_AndAcrossARestart()
    {
        SentBackBook book = new(StorePath);
        book.Add(new SentBack("build", "spec", "split criterion 2", Nine, "theseus", "build-step"));
        book.Answered("build");
        book.Add(new SentBack("build", "report", "no diagrams", Nine.AddHours(1), "theseus", "build-step"));

        Assert.That(new SentBackBook(StorePath).History().Select(sent => (sent.Reason, sent.Project, sent.Step)), Is.EqualTo(new[]
        {
            ("split criterion 2", "theseus", "build-step"), ("no diagrams", "theseus", "build-step"),
        }));
    }

    [Test]
    public void ASendBackStillUnanswered_FromBeforeTheHistoryWasKept_IsInIt()
    {
        new SentBackBook(StorePath).Add(new SentBack("build", "report", "no diagrams", Nine));
        File.Delete(Path.ChangeExtension(StorePath, ".history.jsonl"));

        Assert.That(new SentBackBook(StorePath).History().Single().Reason, Is.EqualTo("no diagrams"));
    }

    [Test]
    public void TheInstruction_SaysWhatToRework_AndHowToHandItBackAgain()
    {
        SentBack report = new("build", "report", "split criterion 2", Nine);
        SentBack spec = new("build", "spec", "split criterion 2", Nine);

        Assert.That(report.Instruction, Does.Contain("split criterion 2").And.Contain("report_back"));
        Assert.That(spec.Instruction, Does.StartWith("The user sent your spec back: split criterion 2."));
        Assert.That(report.Notice("Build"), Is.EqualTo("The user sent Build's report back: split criterion 2"));
    }
}
