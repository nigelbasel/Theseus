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
    public void AListInUseForAMoment_KeepsTheFoldersItHeld()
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
    public void AListLeftAlone_TakesTheNewFolderOnTheNextTry()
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
    public void AListThatDoesNotRead_IsLeftAsItIs(string text)
    {
        File.WriteAllText(_path, text);

        Assert.That(HoldoutFolderFile.Read(_path), Is.Null);
        Assert.That(HoldoutFolderFile.Write(_path, [Now]), Is.False);
        Assert.That(File.ReadAllText(_path), Is.EqualTo(text));
    }

    [Test]
    public void AListGonePartWayThroughASave_IsMadeAgainWithTheFoldersItHeld()
    {
        HoldoutFolderFile.Write(_path, [Before]);
        File.Move(_path, _path + ".bak");

        Assert.That(HoldoutFolderFile.Write(_path, [Now]), Is.True);
        Assert.That(HoldoutFolderFile.Read(_path), Is.EqualTo(new[] { Now, Before }));
    }

    [Test]
    public void AListGone_WithTheVersionBeforeItUnreadable_IsNotMade()
    {
        File.WriteAllText(_path + ".bak", "{ not json");

        Assert.That(HoldoutFolderFile.Write(_path, [Now]), Is.False);
        Assert.That(File.Exists(_path), Is.False);
    }

    [Test]
    public void AListGone_WithNoFolderNewSinceTheVersionBeforeIt_IsMadeAgain()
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
