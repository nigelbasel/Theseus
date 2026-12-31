using Theseus.Model.Persistence;

namespace Theseus.Tests.Persistence;

/// <summary>The stores' own readers take their turn with a save's move, so a save in this process is never refused by one.</summary>
[TestFixture]
public sealed class SaveMovesReadersTests
{
    private static readonly TimeSpan LongEnoughToHaveRead = TimeSpan.FromMilliseconds(500);
    private string _directory = string.Empty;
    private string _path = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-save-readers-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        _path = Path.Combine(_directory, "store.json");
        File.WriteAllText(_path, "old");
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    [Test]
    public void AGuardedRead_WaitsForAMoveUnderWay() =>
        AssertWaitsForTheMove(() => new GuardedFile(_path, "the things", StoreFailureMode.ReadOnly).Read().Text);

    [Test]
    public void ATryRead_WaitsForAMoveUnderWay() => AssertWaitsForTheMove(() => AtomicFile.TryReadAllText(_path));

    private void AssertWaitsForTheMove(Func<string?> read)
    {
        using ManualResetEventSlim moving = new();
        using ManualResetEventSlim moved = new();
        Task move = Task.Run(() => SaveMoves.Shared.Move(_path, () =>
        {
            moving.Set();
            moved.Wait();
        }, _ => { }));
        moving.Wait();

        Task<string?> reading = Task.Run(read);
        bool readDuringTheMove = reading.Wait(LongEnoughToHaveRead);
        moved.Set();
        move.Wait();

        Assert.Multiple(() =>
        {
            Assert.That(readDuringTheMove, Is.False, "the read waited for the move");
            Assert.That(reading.Result, Is.EqualTo("old"));
        });
    }
}
