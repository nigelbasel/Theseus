using System.Windows.Input;
using Theseus.App.ViewModels;
using Theseus.Model.Settings;
using Theseus.Model.Trust;

namespace Theseus.Tests.ViewModels;

/// <summary>The base folders' buttons rewrite Claude Code's file in the background, one press at a time.</summary>
[TestFixture]
public class FolderTrustInBackgroundTests
{
    private readonly Queue<Action> _held = [];
    private readonly List<string> _busy = [];
    private string _root = null!;
    private string _config = null!;
    private FolderTrustViewModel _section = null!;

    [SetUp]
    public void SetUp()
    {
        _held.Clear();
        _busy.Clear();
        _root = Directory.CreateTempSubdirectory("theseus-trust-held-").FullName;
        _config = Path.Combine(_root, "config.json");
        File.WriteAllText(_config, "{}");
        MemorySettingsStore settings = new() { Settings = TheseusSettings.Default with { WorktreesFolder = Folder("work") } };
        _section = new FolderTrustViewModel(new BaseFolderTrust(new ClaudeFolderTrust(_config, Path.Combine(_root, "undo.json")), settings, () => [],
            Path.Combine(_root, "user")), Held)
        {
            ChooseFolder = () => Folder("chosen"),
        };
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_root, recursive: true);

    [TestCase("Add", "Adding ")]
    [TestCase("Reset", "Putting the base folders back")]
    public void APress_ChangesNothingUntilItsWorkIsDone_ThenSaysWhatCameOfIt(string press, string named)
    {
        Command(press).Execute(null);
        (string file, string result) = (File.ReadAllText(_config), _section.Result);
        LandAll();

        Assert.Multiple(() =>
        {
            Assert.That((file, result), Is.EqualTo(("{}", string.Empty)));
            Assert.That(_busy.Single(), Does.StartWith(named));
            Assert.That(File.ReadAllText(_config), Does.Contain("hasTrustDialogAccepted"));
            Assert.That(_section.Result, Does.Contain("Trusted"));
        });
    }

    [Test]
    public void Undo_TakesTheTrustBack_OnceItsWorkIsDone()
    {
        Command("Reset").Execute(null);
        LandAll();
        Command("Undo").Execute(null);
        bool isStillSet = _section.IsSet;
        LandAll();

        Assert.That((isStillSet, _section.IsSet), Is.EqualTo((true, false)));
    }

    [Test]
    public void WhileOnePressIsUnderWay_NoneOfTheThreeCanBePressed()
    {
        ICommand[] all = [Command("Add"), Command("Reset"), Command("Undo")];
        Command("Reset").Execute(null);
        LandAll();

        Command("Reset").Execute(null);
        bool[] meanwhile = [.. all.Select(each => each.CanExecute(null))];
        LandAll();

        Assert.That((meanwhile, all.Select(each => each.CanExecute(null))), Is.EqualTo((new[] { false, false, false }, new[] { true, true, true })));
    }

    [Test]
    public void APressThatFails_SaysWhy_AndCanBeMadeAgain()
    {
        FolderTrustViewModel section = new(new BaseFolderTrust(new ClaudeFolderTrust(_config, Path.Combine(_root, "undo.json")), new MemorySettingsStore(),
            () => throw new IOException("the disk is gone"), Path.Combine(_root, "user")), Held) { ChooseFolder = () => Folder("chosen") };

        section.AddCommand.Execute(null);
        LandAll();

        Assert.That((section.Result, section.AddCommand.CanExecute(null)),
            Is.EqualTo(("The folder trust could not be changed: the disk is gone", true)));
    }

    private ICommand Command(string press) => press switch
    {
        "Add" => _section.AddCommand,
        "Reset" => _section.ResetCommand,
        _ => _section.UndoCommand,
    };

    private string Folder(string name) => Directory.CreateDirectory(Path.Combine(_root, name)).FullName;

    private Task Held(string what, Func<Action> work)
    {
        TaskCompletionSource done = new();
        _busy.Add(what);
        _held.Enqueue(() =>
        {
            work()();
            done.SetResult();
        });

        return done.Task;
    }

    private void LandAll()
    {
        while (_held.TryDequeue(out Action? land))
        {
            land();
        }
    }
}
