using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;
using static Theseus.Tests.Projects.ProjectViewFixtures;

namespace Theseus.Tests.ViewModels;

/// <summary>A piece's records are read in the background, and their window opens once they have been.</summary>
[TestFixture]
public class RecordsOpenInBackgroundTests
{
    private readonly List<RecordsViewModel> _shown = [];
    private readonly List<string> _said = [];
    private readonly List<string> _failed = [];
    private TestProjectsFolder _folder = null!;
    private TaskCompletionSource _turn = null!;

    [SetUp]
    public void SetUp()
    {
        _shown.Clear();
        _said.Clear();
        _failed.Clear();
        _turn = new TaskCompletionSource();
        _folder = TestProjectsFolder.Create();
    }

    [TearDown]
    public void TearDown() => _folder.Dispose();

    [Test]
    public void OpeningRecords_ReadsNothing_UntilItsTurnInTheBackground()
    {
        PieceOfWork piece = OnePiece(_folder, "feature", Files("lessons.md"));
        Opening().Open(piece, "Compound");
        int atThePress = _shown.Count;
        _folder.Write($"{OneProject}/work/{APiece}/lessons.md", "# Written after the press");
        _turn.SetResult();

        Assert.Multiple(() =>
        {
            Assert.That(atThePress, Is.Zero);
            Assert.That(_shown.Single().Text, Is.EqualTo("# Written after the press"));
            Assert.That(_said.Single(), Does.StartWith("Opening the records of "));
        });
    }

    [Test]
    public void RecordsThatCannotBeShown_SaySo()
    {
        PieceOfWork piece = OnePiece(_folder, "feature", Files("lessons.md"));
        new RecordsOpening(Background(), _ => { }, _ => throw new InvalidOperationException("no window")).Open(piece, null);
        _turn.SetResult();

        Assert.That(_failed.Single(), Does.Contain("no window"));
    }

    private RecordsOpening Opening() => new(Background(), _ => { }, _shown.Add);

    private UnwatchedReads Background() => new(async (what, read) =>
    {
        _said.Add(what);
        await _turn.Task;
        read()();
    }, (message, _) => _failed.Add(message));
}
