using Theseus.Model.Links;

namespace Theseus.Tests.Holdout;

/// <summary>The list of folders the guard covers never loses one because it could not be read.</summary>
[TestFixture]
public class HoldoutFolderFileTests
{
    private static readonly HoldoutFolderEntry Before = new("one", @"C:\guarded\one", HoldoutSource.Chosen);
    private static readonly HoldoutFolderEntry Now = new("two", @"C:\guarded\two", HoldoutSource.Chosen);

    private string _folder = string.Empty;
    private string _path = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "theseus-guarded-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        _path = Path.Combine(_folder, "list.json");
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void AListInUse_KeepsTheFoldersItHeld()
    {
        HoldoutFolderFile.Write(_path, [Before]);
        Task<bool> written;

        using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            written = Task.Run(() => HoldoutFolderFile.Write(_path, [Now]));
            SpinWait.SpinUntil(() => written.IsCompleted || Directory.GetFiles(_folder, "*.tmp").Length > 0, TimeSpan.FromSeconds(10));
        }

        Assert.That(written.Result, Is.False);
        Assert.That(HoldoutFolderFile.Read(_path), Is.EqualTo(new[] { Before }));
    }

    [Test]
    public void AListThatWasInUse_TakesTheNewFolderOnTheNextTry()
    {
        HoldoutFolderFile.Write(_path, [Before]);

        using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            HoldoutFolderFile.Write(_path, [Now]);
        }

        Assert.That(HoldoutFolderFile.Write(_path, [Now]), Is.True);
        Assert.That(HoldoutFolderFile.Read(_path), Is.EqualTo(new[] { Now, Before }));
    }

    [TestCase("")]
    [TestCase("null")]
    [TestCase("{}")]
    [TestCase("{\"folders\": [{\"project\": \"one\", \"fol")]
    public void ADamagedList_IsMadeAgain_WithTheFoldersOfTheVersionBeforeIt(string damaged)
    {
        HoldoutFolderFile.Write(_path, [Before]);
        File.Copy(_path, _path + ".bak");
        File.WriteAllText(_path, damaged);
        int told = 0;

        Assert.That(HoldoutFolderFile.Write(_path, [Now], wasDamaged: () => told++), Is.True);
        Assert.That(HoldoutFolderFile.Read(_path), Is.EqualTo(new[] { Now, Before }));
        Assert.That(HoldoutFolderFile.Read(_path + ".bak"), Is.EqualTo(new[] { Before }), "the good version is still the backup");
        Assert.That(File.ReadAllText(_path + HoldoutFolderFile.DamagedCopy), Is.EqualTo(damaged));
        Assert.That(told, Is.EqualTo(1));
    }

    [TestCase(true, "{ not json")]
    [TestCase(true, null)]
    [TestCase(false, "{ not json")]
    public void AListWithNothingLeftToMakeItFrom_HoldsTheFoldersInForce_AndSaysSo(bool isDamaged, string? backup)
    {
        if (isDamaged)
        {
            File.WriteAllText(_path, "{ not json");
        }

        if (backup is not null)
        {
            File.WriteAllText(_path + ".bak", backup);
        }

        int told = 0;
        HoldoutFolderFile.Write(_path, [Now], wasDamaged: () => told++);
        HoldoutFolderFile.Write(_path, [Now], wasDamaged: () => told++);

        Assert.That(HoldoutFolderFile.Read(_path), Is.EqualTo(new[] { Now }));
        Assert.That(told, Is.EqualTo(1));
    }

    [Test]
    public void ARepairStoppedPartWay_IsMadeInFullTheNextTime()
    {
        HoldoutFolderFile.Write(_path, [Before]);
        File.Copy(_path, _path + ".bak");
        File.WriteAllText(_path, "{ not json");
        File.WriteAllText(_path + HoldoutFolderFile.DamagedCopy, "{ not");
        File.WriteAllText(_path + ".left.tmp", "{ not");

        Assert.That(HoldoutFolderFile.Write(_path, [Now]), Is.True);
        Assert.That(HoldoutFolderFile.Read(_path), Is.EqualTo(new[] { Now, Before }));
    }

    [Test]
    public void ADamagedList_IsMadeAgain_WithTheFoldersLastReadFromIt()
    {
        File.WriteAllText(_path, "{ not json");

        HoldoutFolderFile.Write(_path, [Now], [Before]);

        Assert.That(HoldoutFolderFile.Read(_path), Is.EqualTo(new[] { Now, Before }));
    }

    [Test]
    public void ADamagedList_WithTheVersionBeforeItInUse_WaitsForIt()
    {
        HoldoutFolderFile.Write(_path, [Before]);
        File.Copy(_path, _path + ".bak");
        File.WriteAllText(_path, "{ not json");

        using (new FileStream(_path + ".bak", FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.That(HoldoutFolderFile.Write(_path, [Now]), Is.False);
        }

        Assert.That(HoldoutFolderFile.Write(_path, [Now]), Is.True);
        Assert.That(HoldoutFolderFile.Read(_path), Is.EqualTo(new[] { Now, Before }));
    }

    [Test]
    public void AMissingList_IsMadeAgain_WithTheFoldersOfTheVersionBeforeIt()
    {
        HoldoutFolderFile.Write(_path, [Before]);
        File.Move(_path, _path + ".bak");

        Assert.That(HoldoutFolderFile.Write(_path, [Now]), Is.True);
        Assert.That(HoldoutFolderFile.Read(_path), Is.EqualTo(new[] { Now, Before }));
    }

    [Test]
    public void AMissingList_WithNoFolderNew_IsMadeAgain()
    {
        HoldoutFolderFile.Write(_path, [Before]);
        File.Move(_path, _path + ".bak");

        Assert.That(HoldoutFolderFile.Write(_path, [Before]), Is.True);
        Assert.That(HoldoutFolderFile.Read(_path), Is.EqualTo(new[] { Before }));
    }

    [Test]
    public void NoList_HoldsNothingYet_AndIsMade()
    {
        Assert.That(HoldoutFolderFile.Read(_path), Is.Empty);
        Assert.That(HoldoutFolderFile.Write(_path, [Now]), Is.True);
        Assert.That(HoldoutFolderFile.Read(_path), Is.EqualTo(new[] { Now }));
    }
}
