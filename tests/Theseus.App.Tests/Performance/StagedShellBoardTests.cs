using Theseus.App.ViewModels;

namespace Theseus.Tests.Performance;

/// <summary>
/// A shell staged for a measurement saves the board as the app does: a command's change is queued on the window's thread
/// and written to the file afterwards, so the time a press is measured to hold the window holds no write of the board.
/// </summary>
[TestFixture]
[NonParallelizable]
public class StagedShellBoardTests
{
    private SyntheticDataFolder _fixture = null!;
    private StagedShell _shell = null!;

    [OneTimeSetUp]
    public void Build()
    {
        _fixture = SyntheticDataFolder.CreateWithVerifiers();
        _shell = new StagedShell(_fixture.Paths);
        _shell.Shell.ReadOffThread = (_, read) => Task.Run(read);
    }

    [OneTimeTearDown]
    public void Finish()
    {
        _shell.Dispose();
        _fixture.Dispose();
    }

    [Test]
    public void APause_IsQueued_AndWrittenToTheBoardAfterThePress()
    {
        WorkstreamCardViewModel card = _shell.Shell.Board.Cards.First(each => !each.Workstream.IsArchived && !each.Workstream.IsPaused);
        string before = File.ReadAllText(_shell.Fixture.BoardFile);

        _shell.Window.Run(() => card.TogglePausedCommand!.Execute(null));
        string straightAfter = File.ReadAllText(_shell.Fixture.BoardFile);
        _shell.Fixture.FlushBoard();

        Assert.Multiple(() =>
        {
            Assert.That(straightAfter, Is.EqualTo(before), "the press wrote the board file itself");
            Assert.That(File.ReadAllText(_shell.Fixture.BoardFile), Is.Not.EqualTo(before), "the pause never reached the file");
        });
    }
}
