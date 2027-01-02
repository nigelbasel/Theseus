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
    public void AFolderThatCannotBeListed_IsNotUsed_UntilItIs()
    {
        InForce("old");

        using (Held())
        {
            InForce("new");

            Assert.That((_checks.LocationOfProject("alpha").Folder, _checks.LocationOfProject("alpha").Source), Is.EqualTo((string.Empty, HoldoutSource.NotListed)));
            Assert.That(_checks.WhyCannotVerify(Card(), "Card"), Does.Contain("not in the holdout guard's list yet"));
            Assert.That(_checks.WhyNotReady("alpha"), Does.Contain("not in the holdout guard's list yet"));
            Assert.That(_checks.LocationOfProject("alpha").NotUsed, Is.EqualTo(Folder("new")));
            Assert.That(_checks.WayOn(Card()), Is.EqualTo(HoldoutWayOn.None));
            Assert.That(_checks.SayFolderOf("Alpha", "alpha", Folder("new")), Does.Contain("is not used yet"));
        }

        InForce("new");

        Assert.That((Listed("new"), _checks.LocationOfProject("alpha").Folder, _checks.WhyNotReady("alpha")), Is.EqualTo((true, Folder("new"), (string?)null)));
    }

    [Test]
    public void AProjectsFolder_IsNotReady_BeforeTheFirstReading()
    {
        Assert.That(_checks.WhyNotReady("alpha"), Is.EqualTo("the project's holdout folder has not been read yet"));
    }

    [Test]
    public void AProjectTheLastReadingDidNotShow_IsReady_WhenItsFolderIsListed()
    {
        InForce("old");
        _checks.Apply(_holdouts.Read(new Dictionary<string, string> { ["alpha"] = Folder("old") }, _ => HoldoutConvention.None, []), _ => HoldoutConvention.None);

        Assert.That((_checks.WhyNotReady("alpha"), _checks.LocationOfProject("alpha").Folder), Is.EqualTo(((string?)null, Folder("old"))));
    }

    [Test]
    public void AFolderAlreadyListed_IsStillUsed_WhileAnotherProgramHoldsTheList()
    {
        InForce("old");

        using (Held())
        {
            InForce("old");

            Assert.That(_checks.LocationOfProject("alpha").Folder, Is.EqualTo(Folder("old")));
        }
    }

    [Test]
    public void AProjectNotReadYet_HasNoFolderTheGuardDoesNotKnow()
    {
        string unlisted = Folder("beta-scenarios");
        _checks.Apply(Read("old"), _ => new HoldoutConvention(_directory, new RecordedHoldout(unlisted)));

        Assert.That(_checks.LocationOfProject("beta").Folder, Is.Empty);
    }

    [Test]
    public void TheseusOwnFolder_IsUsed_ThoughItIsNotListed()
    {
        Assert.That(_checks.LocationOfProject("gamma").IsDefault, Is.True);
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

    private FileStream Held() => new(_list, FileMode.Open, FileAccess.Read, FileShare.None);

    private string Folder(string name) => Path.Combine(_directory, name);

    private bool Listed(string name) => HoldoutFolderFile.Read(_list)!.Any(entry => entry.Folder == Folder(name));

    private void InForce(string folder) => _checks.Apply(Read(folder), _ => HoldoutConvention.None);

    private HoldoutReading Read(string folder) =>
        _holdouts.Read(new Dictionary<string, string> { ["alpha"] = Folder(folder) }, _ => HoldoutConvention.None, [Card()]);

    private static Workstream Card() => ProjectCards.Card("card", "alpha");
}
