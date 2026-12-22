using Theseus.Infrastructure.Persistence.Projects;

namespace Theseus.Tests.Projects;

/// <summary>An overview report is written over the last one though another program has that one open for a moment.</summary>
[TestFixture]
public class OverviewRecordFilesTests
{
    private string _folder = null!;

    [SetUp]
    public void SetUp() => _folder = Directory.CreateTempSubdirectory("theseus-overview-files-").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void AFileOpenElsewhereForAMoment_IsStillReplaced()
    {
        string path = Path.Combine(_folder, "OVERVIEW.md");
        File.WriteAllText(path, "Before.");
        FileStream open = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        Task closing = Task.Delay(TimeSpan.FromMilliseconds(200)).ContinueWith(_ => open.Dispose(), TaskScheduler.Default);

        new OverviewRecordFiles().Write(path, "After.");
        closing.Wait();

        Assert.That(File.ReadAllText(path), Is.EqualTo("After."));
        Assert.That(Directory.GetFiles(_folder), Has.Length.EqualTo(1));
    }
}
