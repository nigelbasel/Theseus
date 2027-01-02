using Theseus.App.ViewModels;

namespace Theseus.Tests.ViewModels;

/// <summary>A proposal's brief is read in the background, and its window opens once it has been.</summary>
[TestFixture]
public class BriefOpensInBackgroundTests
{
    private string _folder = null!;

    [SetUp]
    public void SetUp() => _folder = Directory.CreateTempSubdirectory("theseus-brief-").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void OpeningABrief_ReadsNothing_UntilItsTurnInTheBackground()
    {
        string brief = Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "ledger-export")).FullName, "BRIEF.md");
        File.WriteAllText(brief, "# At the press");
        List<RecordsViewModel> shown = [];
        List<string> said = [];
        List<Func<Action>> waiting = [];
        UnwatchedReads background = new((what, read) =>
        {
            said.Add(what);
            waiting.Add(read);

            return Task.CompletedTask;
        }, (_, _) => { });

        new RecordsOpening(background, _ => { }, shown.Add).OpenBrief(brief);
        int atThePress = shown.Count;
        File.WriteAllText(brief, "# Written after the press");
        waiting.Single()()();

        Assert.Multiple(() =>
        {
            Assert.That(atThePress, Is.Zero);
            Assert.That(said.Single(), Is.EqualTo("Opening the brief of ledger-export…"));
            Assert.That(shown.Single().Title, Is.EqualTo("Brief: ledger-export"));
            Assert.That(shown.Single().Text, Is.EqualTo("# Written after the press"));
        });
    }
}
