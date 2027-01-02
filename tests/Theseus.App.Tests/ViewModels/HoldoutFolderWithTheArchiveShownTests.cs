using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// A project's holdout folder found by convention is the same whatever the board shows: with the archive shown, a step's
/// tests are not sent to Theseus's own, empty, folder.
/// </summary>
[TestFixture]
public class HoldoutFolderWithTheArchiveShownTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;
    private string _clones = null!;
    private string _beside = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(Nine);
        _projects = TestProjectsFolder.Create();
        _clones = Directory.CreateTempSubdirectory("theseus-clones-").FullName;
        string clone = Path.Combine(_clones, "a-repo");
        Directory.CreateDirectory(Path.Combine(clone, ".git"));
        _beside = Directory.CreateDirectory(clone + HomeRepo.HoldoutSuffix).FullName;
        _projects.Write($"alpha/{ProjectFile.FileName}", TestProjectsFolder.ProjectText("Alpha",
            body: "## Repos\n\n| Repo | Role |\n|---|---|\n| a-repo | code |\n\n"
                + TestProjectsFolder.OneObjective("step").Replace("A workstream", "step", StringComparison.Ordinal)));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
        _fixture.Card("step");
        _fixture.Plans.Update("step", plan => plan with { Cwd = clone });
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
        Directory.Delete(_clones, recursive: true);
    }

    [Test]
    public void AStepsTests_AreGivenTheFolderBesideTheRepo_WithTheArchiveShownOrNot()
    {
        Reconciled();
        Assert.That(Given(), Is.EqualTo(((string?)null, _beside)));

        _fixture.Shell.Board.ShowArchived = true;
        Reconciled();

        Assert.That(Given(), Is.EqualTo(((string?)null, _beside)), "with the archive shown");
    }

    [Test]
    public void WithTheArchiveShownFromTheStart_TheyAreGivenItToo()
    {
        _fixture.Shell.Board.ShowArchived = true;
        Reconciled();

        Assert.That(Given(), Is.EqualTo(((string?)null, _beside)));
    }

    // Read from the folders in force, since asking for a step's folder makes Theseus's own when the convention is not found.
    private (string? NotBecause, string? Folder) Given() => (_fixture.Shell.NoHoldoutBecauseOf("step"),
        _fixture.Shell.Settings.HoldoutEntries.FirstOrDefault(entry => entry.Project == "alpha")?.Folder);

    // The project files are read on other threads, and the folders once a refresh has them.
    private void Reconciled()
    {
        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Shell.Reconcile.Run();
            _fixture.Dispatcher.RunAll();

            return Given() is (null, { Length: > 0 });
        }, TimeSpan.FromSeconds(10)), Is.True, "the step was never given a folder");

        _fixture.Shell.Reconcile.Run();
        _fixture.Dispatcher.RunAll();
    }
}
