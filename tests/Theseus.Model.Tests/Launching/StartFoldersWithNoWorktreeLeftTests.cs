using Theseus.Model.Domain;
using Theseus.Model.Launching;

namespace Theseus.Tests.Launching;

/// <summary>
/// A card whose only worktree was removed, its workstream folder left behind: the session still starts there, and its opening
/// says the repositories are gone, rather than listing none and telling it to read their instructions.
/// </summary>
[TestFixture]
public class StartFoldersWithNoWorktreeLeftTests
{
    private string _root = null!;

    [SetUp]
    public void SetUp() => _root = Path.Combine(Path.GetTempPath(), "theseus-start-gone-" + Guid.NewGuid().ToString("N"));

    [TearDown]
    public void TearDown() => Directory.Delete(_root, recursive: true);

    [Test]
    public void AWorkstreamFolderWhoseWorktreeIsGone_IsStartedIn_AndTheOpeningSaysTheRepositoriesNoLongerExist()
    {
        string work = Directory.CreateDirectory(Path.Combine(_root, "work")).FullName;
        string holder = Directory.CreateDirectory(Path.Combine(work, "feature")).FullName;
        string records = Directory.CreateDirectory(Path.Combine(_root, "notes")).FullName;
        string gone = Path.Combine(holder, "repo");
        Workstream card = new("card", "Card", "#208DD7", false, records, [gone], "Carry on.", 0, "New", false, false, false, null, [], null,
            DateTimeOffset.UnixEpoch);

        Workstream arranged = StartFolders.Arrange(card, work, null, Path.Combine(_root, "claude", "projects")).Workstream;

        Assert.Multiple(() =>
        {
            Assert.That(arranged.WorkingDirectory, Is.EqualTo(holder));
            Assert.That(arranged.StartInstruction, Is.EqualTo($"This session starts in {holder}. The repositories the card lists there no longer exist: {gone}."));
        });
    }
}
