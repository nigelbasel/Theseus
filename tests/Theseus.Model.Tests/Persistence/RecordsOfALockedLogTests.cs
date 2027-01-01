using Theseus.Model.Persistence;

namespace Theseus.Tests.Persistence;

/// <summary>A log another program holds reads as empty only until it is let go.</summary>
[TestFixture]
public class RecordsOfALockedLogTests
{
    [Test]
    public void ALogReadWhileItWasHeld_IsReadAgainOnceItIsFree()
    {
        string path = Path.Combine(Path.GetTempPath(), $"theseus-log-{Guid.NewGuid():N}.jsonl");

        try
        {
            JsonLinesLog<Line> log = new(path, onlyWriter: true);
            File.WriteAllText(path, "{\"Said\":\"hello\"}\n");
            int whileHeld;

            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                whileHeld = log.Read().Count;
            }

            Assert.That((whileHeld, log.Read().Count), Is.EqualTo((0, 1)));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed record Line(string Said);
}
