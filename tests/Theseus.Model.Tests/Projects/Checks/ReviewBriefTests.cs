using Theseus.Model.Launching;
using Theseus.Model.Projects;

namespace Theseus.Tests.Projects.Checks;

/// <summary>Every review checks readability, whatever the step's brief, and names a kind for each check so they can be counted.</summary>
[TestFixture]
public class ReviewBriefTests
{
    private static string Brief => new ReviewBrief("Build the login", @"C:\home\work\login", "nigel/theseus", 1, [], "The coding rules.").Text;

    [TestCase(FindingKind.Naming, "clear names and structure")]
    [TestCase(FindingKind.ClassSize, "small classes")]
    [TestCase(FindingKind.PartialClass, "partial files")]
    [TestCase(FindingKind.ExtraComment, "minimal comments")]
    [TestCase(FindingKind.CommentDrift, "disagrees with the code")]
    [TestCase(FindingKind.Diagram, "each diagram in a changed document")]
    [TestCase(FindingKind.CodingRule, "breach of the coding rules")]
    public void EveryReview_ChecksReadability_EachWithItsOwnKind(FindingKind kind, string check)
    {
        Assert.That(Brief.Split(Environment.NewLine).Any(line => line.Contains(check, StringComparison.Ordinal) && line.Contains($"kind {kind}", StringComparison.Ordinal)),
            Is.True, $"{kind} is checked as \"{check}\"");
    }

    [Test]
    public void TheReviewer_ChangesNothing_AndRecordsWithRecordReview()
    {
        Assert.That(Brief, Does.Contain("you change nothing").And.Contain("record_review"));
    }

    [Test]
    public void TheTestsBrief_WithNoHoldout_SaysThereAreNoHiddenScenarios()
    {
        Assert.That(new TestsBrief("Build the login", "login", @"C:\home\work\login", "nigel/theseus", string.Empty, 1).Text,
            Does.Contain("no hidden scenarios").And.Contain("record_tests"));
    }

    [Test]
    public void TheTestsBrief_HasEachFailingTestRunOnTheBaseCommit_InTheScratchWorktree()
    {
        Assert.That(new TestsBrief("Build the login", "login", @"C:\home\work\login", "nigel/theseus", string.Empty, 1).Text,
            Does.Contain("git merge-base HEAD origin/nigel/theseus").And.Contain(ScratchFolders.Variable).And.Contain("up to three times")
                .And.Contain("those that pass on the base commit, in failures").And.Contain("in failing_on_base"));
    }
}
