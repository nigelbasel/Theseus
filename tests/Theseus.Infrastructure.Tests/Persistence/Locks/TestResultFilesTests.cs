using Theseus.Infrastructure.Persistence.Locks;

namespace Theseus.Tests.Persistence.Locks;

/// <summary>Result files on disk.</summary>
[TestFixture]
public class TestResultFilesTests
{
    [Test]
    public void AFile_IsReadWhole_AndAMissingOneIsNull()
    {
        string file = Path.GetTempFileName();

        try
        {
            File.WriteAllText(file, "<TestRun />");

            Assert.That(new TestResultFiles().Read(file), Is.EqualTo("<TestRun />"));
            Assert.That(new TestResultFiles().Read(file + ".missing"), Is.Null);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
