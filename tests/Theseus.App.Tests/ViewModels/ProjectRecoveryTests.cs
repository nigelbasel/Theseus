using Theseus.App.ViewModels;
using Theseus.Infrastructure.Persistence.Projects;
using Theseus.Model.Persistence;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

[TestFixture]
public sealed class ProjectRecoveryTests
{
    private TestProjectsFolder _projects = null!;
    private string _data = null!;
    private StoredProjects _stored = null!;
    private List<string> _said = null!;
    private List<string> _readAgain = null!;
    private ProjectRecovery _recovery = null!;

    [SetUp]
    public void SetUp()
    {
        _projects = TestProjectsFolder.Create();
        _projects.Write("shop/project.md", TestProjectsFolder.ProjectText("Shop"));
        _data = Directory.CreateTempSubdirectory("theseus-data").FullName;
        _said = [];
        _readAgain = [];
        Restart();
    }

    [TearDown]
    public void TearDown()
    {
        _projects.Dispose();
        Directory.Delete(_data, recursive: true);
    }

    private ProjectFileReading Read() => _stored.ReadAll(_projects.Folder).Single();

    private ProjectCardViewModel CardOf(ProjectFileReading reading)
    {
        ProjectCardViewModel card = new("shop", "Shop") { IsDimmed = !reading.IsReadable };
        _recovery.Offer(card, reading);

        return card;
    }

    private ProjectFileReading Damaged()
    {
        File.WriteAllText(Directory.GetFiles(Path.Combine(_data, "projects"), "*.json").Single(), "{");
        Restart();

        return Read();
    }

    // A Theseus started afresh over the same data folder, since a plan once read is kept in memory.
    private void Restart()
    {
        ProjectDocumentRepository repository = new(new DataFiles(_data), new StoreHealth());
        string copies = Path.Combine(_data, "projects");
        _stored = new StoredProjects(repository, new ProjectIntake(repository, new ProjectFileImport(copies, () => DateTimeOffset.UnixEpoch)),
            new ProjectFileExport(copies, () => DateTimeOffset.UnixEpoch), () => DateTimeOffset.UnixEpoch);
        _recovery = new ProjectRecovery(_stored, (_, work) =>
        {
            work()();

            return Task.CompletedTask;
        }, _readAgain.Add, _said.Add);
    }

    [Test]
    public void ACardWhosePlanIsDamaged_OffersTheWaysBack_AndNoUpdate()
    {
        Read();
        ProjectCardViewModel card = CardOf(Damaged());

        Assert.That((card.NeedsRecovery, card.OffersUpdate), Is.EqualTo((true, false)));
        Assert.That(ProjectUpdate.ProblemOf(Read()), Does.StartWith("Theseus cannot read its plan"));
    }

    [Test]
    public void ACardWhoseFileWasNotBroughtIn_OffersUpdate_AndNoWayBack()
    {
        _projects.Write("shop/project.md", "no title\n");
        ProjectCardViewModel card = CardOf(Read());

        Assert.That((card.NeedsRecovery, card.OffersUpdate), Is.EqualTo((false, true)));
    }

    [Test]
    public void Retry_ReadsItAgain()
    {
        Read();
        CardOf(Damaged()).RetryCommand!.Execute(null);

        Assert.That(_readAgain, Is.EqualTo(new[] { "shop" }));
    }

    [Test]
    public void RestoreBackup_GoesBack_ReadsItAgain_AndSaysSo()
    {
        _stored.Change(Read(), project => project.SetTitle("Shop", "One"));
        _stored.Change(Read(), project => project.SetTitle("One", "Two"));

        CardOf(Damaged()).RestoreBackupCommand!.Execute(null);

        Assert.That(Read().File!.Title, Is.EqualTo("One"));
        Assert.That(_readAgain, Is.EqualTo(new[] { "shop" }));
        Assert.That(_said, Is.EqualTo(new[] { "shop went back to its last backup." }));
    }

    [Test]
    public void RestoreBackup_WithNone_SaysSo_AndChangesNothing()
    {
        Read();
        CardOf(Damaged()).RestoreBackupCommand!.Execute(null);

        Assert.That(_said.Single(), Is.EqualTo("shop is as it was: there is no earlier plan of shop that reads."));
        Assert.That(_readAgain, Is.Empty);
    }

    [Test]
    public void ImportAgain_TakesThePlanFromItsFile()
    {
        _stored.Change(Read(), project => project.SetTitle("Shop", "One"));

        CardOf(Damaged()).ImportAgainCommand!.Execute(null);

        Assert.That(Read().File!.Title, Is.EqualTo("One"));
        Assert.That(_said, Is.EqualTo(new[] { "shop was brought in again from its project.md." }));
    }
}
