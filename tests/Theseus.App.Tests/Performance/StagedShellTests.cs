namespace Theseus.Tests.Performance;

[TestFixture]
public class StagedShellTests
{
    [Test]
    public void AStagedShell_IsHandedOverWithItsProjectsOnTheBoard()
    {
        using SyntheticDataFolder fixture = SyntheticDataFolder.CreateWithVerifiers();
        using StagedShell staged = new(fixture.Paths);

        Assert.That(staged.Shell.BusyLine.IsBusy, Is.False, staged.Shell.BusyLine.Text);
        Assert.That(staged.Shell.Board.ProjectCards, Has.Count.EqualTo(SyntheticDataFolder.ProjectCount));
    }
}
