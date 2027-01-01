using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// The holdout guard is another process, and protects the folders its file lists: a folder is in that file before Theseus
/// uses it, and none leaves it.
/// </summary>
[TestFixture]
public class GuardedHoldoutsTests
{
    private string _directory = null!;
    private string _list = null!;
    private HoldoutChecks _checks = null!;
    private GuardedHoldouts _holdouts = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = Directory.CreateTempSubdirectory("theseus-guarded-").FullName;
        _list = Path.Combine(_directory, "listed.json");
        _checks = new HoldoutChecks(_directory);
        _holdouts = new GuardedHoldouts(_checks, _list, () => { }, (_, _) => { });
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    [Test]
    public void AFolder_IsListedForTheGuard_BeforeItIsInForce()
    {
        InForce("old");

        HoldoutReading reading = Read("new");

        Assert.That((Listed("new"), _checks.LocationOfProject("alpha").Folder), Is.EqualTo((true, Folder("old"))), "listed, and not yet in force");

        _checks.Apply(reading, _ => HoldoutConvention.None);

        Assert.That(_checks.LocationOfProject("alpha").Folder, Is.EqualTo(Folder("new")));
    }

    [Test]
    public void AFolderNoLongerInForce_StaysListed()
    {
        InForce("old");
        InForce("new");

        Assert.That((Listed("old"), Listed("new")), Is.EqualTo((true, true)));
    }

    [Test]
    public void AReadingThatIsNeverApplied_OnlyAddsToTheList()
    {
        InForce("old");

        _ = Read("passed-over");

        Assert.That((Listed("old"), Listed("passed-over"), _checks.LocationOfProject("alpha").Folder), Is.EqualTo((true, true, Folder("old"))));
    }

    [Test]
    public void ReadingsMadeAtOnce_AllStayListed()
    {
        string[] folders = [.. Enumerable.Range(0, 12).Select(each => $"at-once-{each}")];

        Parallel.ForEach(folders, folder => Read(folder));

        Assert.That(folders.Where(folder => !Listed(folder)), Is.Empty);
    }

    [Test]
    public void AReading_SaysItIsListed_OnceItIs()
    {
        Assert.That((Read("new").IsListed, Read("new").IsListed), Is.EqualTo((true, true)));
    }

    private string Folder(string name) => Path.Combine(_directory, name);

    private bool Listed(string name) => HoldoutFolderFile.Read(_list)!.Any(entry => entry.Folder == Folder(name));

    private void InForce(string folder) => _checks.Apply(Read(folder), _ => HoldoutConvention.None);

    private HoldoutReading Read(string folder) =>
        _holdouts.Read(new Dictionary<string, string> { ["alpha"] = Folder(folder) }, _ => HoldoutConvention.None, [Card()]);

    private static Workstream Card() => ProjectCards.Card("card", "alpha");
}
