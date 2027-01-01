using System.Text.Json;
using Theseus.Model.Persistence;

namespace Theseus.Tests.Persistence;

[TestFixture]
public class AtomicFileTests
{
    // How long a save may take to reach the step a test waits for: its disk flushes, not the step itself, set that.
    private static readonly TimeSpan ReachesTheStep = TimeSpan.FromSeconds(30);
    // A save that gave up before the test wrote its version elsewhere would leave nothing for the test to see.
    private static readonly TimeSpan OutlastsTheTest = TimeSpan.FromMinutes(1);
    private string _directory = string.Empty;
    private string _path = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-atomic-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        _path = Path.Combine(_directory, "store.json");
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    [Test]
    public void Read_SaysMissing_WhenThereIsNoFile()
    {
        Assert.That(new GuardedFile(_path, "the things", StoreFailureMode.ReadOnly).Read().Outcome, Is.EqualTo(FileReadOutcome.Missing));
    }

    [Test]
    public void Read_ReturnsTheText_WhenTheFileIsThere()
    {
        File.WriteAllText(_path, "[1]");

        FileReading reading = new GuardedFile(_path, "the things", StoreFailureMode.ReadOnly).Read();

        Assert.That((reading.Outcome, reading.Text), Is.EqualTo((FileReadOutcome.Read, "[1]")));
    }

    [Test]
    public void Read_SaysUnreadable_NotMissing_WhenAnotherProcessHoldsTheFileExclusively()
    {
        File.WriteAllText(_path, "[1]");
        using FileStream held = new(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        FileReading reading = new GuardedFile(_path, "the things", StoreFailureMode.ReadOnly).Read();

        Assert.That(reading.Outcome, Is.EqualTo(FileReadOutcome.Unreadable));
        Assert.That(reading.Problem, Is.Not.Empty);
    }

    [Test]
    public void WriteAllText_KeepsTheVersionItReplaced_AsTheBackup()
    {
        AtomicFile.WriteAllText(_path, "first");
        AtomicFile.WriteAllText(_path, "second");

        Assert.That((File.ReadAllText(_path), File.ReadAllText(_path + ".bak")), Is.EqualTo(("second", "first")));
    }

    [Test]
    public void WriteAllText_LeavesNoTemporaryFileBehind()
    {
        AtomicFile.WriteAllText(_path, "first");
        AtomicFile.WriteAllText(_path, "second");

        Assert.That(Directory.GetFiles(_directory, "*.tmp"), Is.Empty);
    }

    [Test]
    public void ReadDuringSaves_TheFileIsAlwaysThere()
    {
        AtomicFile.WriteAllText(_path, "0");
        GuardedFile file = new(_path, "the things", StoreFailureMode.ReadOnly);
        HashSet<FileReadOutcome> read = [];

        Task saving = Task.Run(() =>
        {
            for (int save = 1; save <= 100; save++)
            {
                AtomicFile.WriteAllText(_path, save.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        });

        while (!saving.IsCompleted)
        {
            read.Add(file.Read().Outcome);
        }

        Assert.That(saving.Exception, Is.Null);
        Assert.That(read, Is.EquivalentTo(new[] { FileReadOutcome.Read }));
    }

    [TestCase("store.json", FileShare.Read, TestName = "StoppedBeforeTheNewVersionTakesItsPlace_TheOldOneAndItsBackupAreWhole")]
    [TestCase("store.json.bak", FileShare.None, TestName = "StoppedBeforeTheBackupIsReplaced_TheOldVersionIsWhole")]
    public void StoppedPartWay_TheOldVersionIsWhole(string heldFile, FileShare share)
    {
        AtomicFile.WriteAllText(_path, "first");
        AtomicFile.WriteAllText(_path, "second");
        FileStream held = new(Path.Combine(_directory, heldFile), FileMode.Open, FileAccess.Read, share);
        Task saving = Task.Run(() => AtomicFile.WriteAllText(_path, "third"));

        // Held open, the file stops the save at its step, so what is on disk now is what a kill there would leave.
        Func<bool> stopped = share == FileShare.None
            ? () => Directory.GetFiles(_directory, "*.bak.tmp").Any(file => new FileInfo(file).Length > 0)
            : () => AtomicFile.TryReadAllText(_path + ".bak") == "second";
        Assert.That(SpinWait.SpinUntil(stopped, TimeSpan.FromSeconds(2)), Is.True);
        string? old = new GuardedFile(_path, "the things", StoreFailureMode.ReadOnly).Read().Text;
        FileReading backup = new GuardedFile(_path + ".bak", "the backup", StoreFailureMode.ReadOnly).Read();
        held.Dispose();
        saving.Wait();

        Assert.That(old, Is.EqualTo("second"));
        Assert.That((backup.Outcome, backup.Text), Is.EqualTo(share == FileShare.None
            ? (FileReadOutcome.Unreadable, (string?)null)
            : (FileReadOutcome.Read, "second")));
        Assert.That((File.ReadAllText(_path), File.ReadAllText(_path + ".bak")), Is.EqualTo(("third", "second")));
    }

    [Test]
    public void AVersionSavedElsewhere_WhileASaveRetries_BecomesTheBackup()
    {
        AtomicFile.WriteAllText(_path, "old");
        GuardedFile backup = new(_path + ".bak", "the backup", StoreFailureMode.ReadOnly);
        FileStream held = new(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        Task saving = Task.Run(() => AtomicFile.WriteAllText(_path, "new", givesUpAfter: OutlastsTheTest));
        Assert.That(SpinWait.SpinUntil(() => backup.Read().Text == "old", ReachesTheStep), Is.True);

        using (FileStream elsewhere = new(_path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
        {
            elsewhere.Write("saved elsewhere"u8);
        }

        Assert.That(SpinWait.SpinUntil(() => backup.Read().Text == "saved elsewhere", ReachesTheStep), Is.True);
        held.Dispose();
        saving.Wait();

        Assert.That((File.ReadAllText(_path), File.ReadAllText(_path + ".bak")), Is.EqualTo(("new", "saved elsewhere")));
    }

    [TestCase("store.json", FileShare.Read)]
    [TestCase("store.json", FileShare.ReadWrite | FileShare.Delete)]
    [TestCase("store.json", FileShare.None)]
    [TestCase("store.json.bak", FileShare.None)]
    public void WriteAllText_Throws_AndLeavesTheFileAsItWas_WhenAFileStaysHeld(string heldFile, FileShare share)
    {
        AtomicFile.WriteAllText(_path, "first");
        AtomicFile.WriteAllText(_path, "kept");
        using FileStream held = new(Path.Combine(_directory, heldFile), FileMode.Open, FileAccess.Read, share);

        Assert.That(() => AtomicFile.WriteAllText(_path, "lost"), Throws.InstanceOf<IOException>().Or.InstanceOf<UnauthorizedAccessException>());
        held.Dispose();
        Assert.That(File.ReadAllText(_path), Is.EqualTo("kept"));
        Assert.That(Directory.GetFiles(_directory, "*.tmp"), Is.Empty);
    }

    [Test]
    public void TwoThreadsWriting_AlwaysLeaveOneWholeVersion_AndNeitherFails()
    {
        string Version(int writer, int round) => JsonSerializer.Serialize(new { writer, round, padding = new string('x', 20_000) });

        List<Exception> failures = [];
        List<string> unreadable = [];
        bool writing = true;

        Thread reader = new(() =>
        {
            while (Volatile.Read(ref writing))
            {
                if (new GuardedFile(_path, "the things", StoreFailureMode.ReadOnly).Read() is { Outcome: FileReadOutcome.Read, Text: { } text })
                {
                    try
                    {
                        JsonDocument.Parse(text).Dispose();
                    }
                    catch (JsonException)
                    {
                        lock (unreadable)
                        {
                            unreadable.Add(text.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
                        }
                    }
                }
            }
        });

        Thread[] writers = [.. Enumerable.Range(0, 2).Select(writer => new Thread(() =>
        {
            for (int round = 0; round < 100; round++)
            {
                try
                {
                    AtomicFile.WriteAllText(_path, Version(writer, round));
                }
                catch (Exception exception)
                {
                    lock (failures)
                    {
                        failures.Add(exception);
                    }
                }
            }
        }))];

        reader.Start();
        foreach (Thread writer in writers)
        {
            writer.Start();
        }

        foreach (Thread writer in writers)
        {
            writer.Join();
        }

        Volatile.Write(ref writing, false);
        reader.Join();

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(unreadable, Is.Empty, "a reader saw part of a version");
            Assert.That(() => JsonDocument.Parse(File.ReadAllText(_path)).Dispose(), Throws.Nothing);
            Assert.That(Directory.GetFiles(_directory, "*.tmp"), Is.Empty);
        });
    }
}
