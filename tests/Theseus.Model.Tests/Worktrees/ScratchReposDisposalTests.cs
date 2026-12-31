namespace Theseus.Tests.Worktrees;

[TestFixture]
public class ScratchReposDisposalTests
{
    [Test]
    public void Disposing_WaitsForAFileStillHeldInTheFolder_ThenRemovesIt()
    {
        ScratchRepos scratch = new();
        string held = Path.Combine(scratch.Root, "objects.pack");
        FileStream stream = new(held, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        Task release = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(2));
            await stream.DisposeAsync();
        });

        scratch.Dispose();
        release.Wait();

        Assert.That(Directory.Exists(scratch.Root), Is.False);
    }
}
