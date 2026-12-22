using Theseus.Model.Projects;

namespace Theseus.Tests.Projects.Checks;

/// <summary>Both sides of each changed file, read from one git diff.</summary>
[TestFixture]
public class WholeFileDiffTests
{
    [Test]
    public void AChangedFile_IsReadAsItWasAndAsItIs()
    {
        TestFileChange file = new WholeFileDiff("diff --git a/tests/A.cs b/tests/A.cs\nindex 1..2 100644\n--- a/tests/A.cs\n+++ b/tests/A.cs\n"
            + "@@ -1,3 +1,3 @@\n one\n-two\n+2\n three\n\\ No newline at end of file\n").Files.Single();

        Assert.That(file, Is.EqualTo(new TestFileChange("tests/A.cs", "one\ntwo\nthree\n", "one\n2\nthree\n")));
    }

    [Test]
    public void AFileAddedAndAFileDeleted_AreEachNamed()
    {
        IReadOnlyList<TestFileChange> files = new WholeFileDiff(
            "diff --git a/New.cs b/New.cs\nnew file mode 100644\n--- /dev/null\n+++ b/New.cs\n@@ -0,0 +1 @@\n+new\n"
            + "diff --git a/Old.cs b/Old.cs\ndeleted file mode 100644\n--- a/Old.cs\n+++ /dev/null\n@@ -1 +0,0 @@\n-old\n").Files;

        Assert.That(files, Is.EqualTo(new[] { new TestFileChange("New.cs", string.Empty, "new\n"), new TestFileChange("Old.cs", "old\n", string.Empty) }));
    }

    [Test]
    public void ALineThatLooksLikeAHeader_IsRead_AsALineOfItsFile()
    {
        TestFileChange file = new WholeFileDiff("diff --git a/a.sql b/a.sql\n--- a/a.sql\n+++ b/a.sql\n@@ -1 +1 @@\n--- a/note\n+++ b/note\n").Files.Single();

        Assert.That(file, Is.EqualTo(new TestFileChange("a.sql", "-- a/note\n", "++ b/note\n")));
    }

    [Test]
    public void AFileThatIsNotText_IsLeftOut()
    {
        Assert.That(new WholeFileDiff("diff --git a/a.png b/a.png\nBinary files a/a.png and b/a.png differ\n").Files, Is.Empty);
    }
}
