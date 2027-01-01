using Theseus.App.ViewModels;
using Theseus.Model.Persistence;

namespace Theseus.Tests.ViewModels;

/// <summary>Restoring from a snapshot restarts Theseus only once the snapshot asked for is on disk.</summary>
[TestFixture]
public class SnapshotRestoreInBackgroundTests
{
    private readonly Queue<(Func<Action> Work, TaskCompletionSource Landed)> _waiting = [];
    private readonly List<string> _warned = [];
    private string _data = null!;
    private int _restarts;
    private SnapshotsViewModel _options = null!;

    [SetUp]
    public void SetUp()
    {
        _waiting.Clear();
        _warned.Clear();
        _restarts = 0;
        _data = Directory.CreateTempSubdirectory("theseus-restore-").FullName;
        File.WriteAllText(Path.Combine(_data, "board.json"), "[]");
        new DataSnapshots(_data).Take("start-up");
        _options = new SnapshotsViewModel(new DataSnapshots(_data), (_, _, _) => true, () => _restarts++, Held, _warned.Add);
        _options.Load();
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_data, recursive: true);

    [Test]
    public void Theseus_RestartsOnlyOnceTheSnapshotIsSet()
    {
        _options.RestoreCommand.Execute(null);
        int before = _restarts;

        Land();

        Assert.That((before, _restarts), Is.EqualTo((0, 1)));
        Assert.That(new DataSnapshots(_data).ApplyPendingRestore(), Does.StartWith("Restored"));
    }

    [Test]
    public void ASecondPress_WhileTheFirstIsUnderWay_DoesNothing()
    {
        _options.RestoreCommand.Execute(null);
        _options.RestoreCommand.Execute(null);

        Assert.That(_waiting, Has.Count.EqualTo(1));
    }

    [Test]
    public void ASnapshotThatCannotBeSet_IsSaid_AndTheseusIsNotRestarted()
    {
        string pending = Path.Combine(_data, "restore-pending.txt");
        Directory.CreateDirectory(pending);

        _options.RestoreCommand.Execute(null);
        Land();

        Assert.That((_restarts, _warned.Count), Is.EqualTo((0, 1)));
        Assert.That(_warned[0], Does.StartWith("The snapshot was not restored: "));
    }

    private Task Held(string what, Func<Action> work)
    {
        TaskCompletionSource landed = new();
        _waiting.Enqueue((work, landed));

        return landed.Task;
    }

    private void Land()
    {
        (Func<Action> work, TaskCompletionSource landed) = _waiting.Dequeue();
        work()();
        landed.SetResult();
    }
}
