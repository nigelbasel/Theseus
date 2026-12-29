namespace Theseus.Model.Projects;

/// <summary>What Theseus found when it compared a step's tests, as its reviewer reads it.</summary>
/// <param name="Compared">What it found.</param>
/// <param name="BaseBranch">The project's primary branch, or empty when none is named.</param>
public sealed record ComparedTestsForReview(ComparedTests Compared, string BaseBranch)
{
    /// <summary>The text; empty when there is nothing for the reviewer to do.</summary>
    public string Text => string.Join(Environment.NewLine, Lines()).Trim();

    private IEnumerable<string> Lines()
    {
        if (Compared.Weakened.Count > 0)
        {
            yield return string.Empty;
            yield return "Theseus compared the test files with the commit the branch was made from, and these check less than they did. Each is a finding already, "
                + "so do not raise it. For each, read implementation.md: only when the builder's note there says the test expected the wrong thing, and it did, "
                + "give the id in accepted_test_notes with why. When the note says the test was moved unchanged and names where it is now, read it there: "
                + "only when it is there and asserts the same, give the id with moved_to, its file, test_now, its name there, and why. "
                + "With no such note, or one that is wrong, leave it out and it stands:";

            foreach (CheckFinding finding in Compared.Weakened)
            {
                yield return $"- {finding.Id}: {finding.Text}";
            }

            if (Compared.IsCarriedOver && BaseBranch.Length > 0)
            {
                yield return $"Theseus could not compare them again. For each, if the change has landed and the test on origin/{BaseBranch} checks as much as it did "
                    + "before, put the id above in fixed_since as what, with the commit that put the test back.";
            }
        }

        if (Compared.ChangedExpectations.Count > 0)
        {
            yield return string.Empty;
            yield return "These assertions expect something else than they did. Raise one (kind Tests) when what it expects now is not what the spec asks:";

            foreach (string changed in Compared.ChangedExpectations)
            {
                yield return $"- {changed}";
            }
        }

        if (Compared.Landed.Count > 0)
        {
            yield return string.Empty;
            yield return "These check less than they did, in work that landed since an earlier pass. Theseus cannot tell this step's work from other work that landed with it. "
                + "Look at who changed each (git log), raise one that this step weakened (kind DisabledTest), and say in your comments that you looked:";

            foreach (string what in Compared.Landed)
            {
                yield return $"- {what}";
            }
        }

        if (Compared.NotCompared.Count > 0)
        {
            yield return string.Empty;
            yield return "Theseus could not compare these, so look yourself for tests deleted, loosened or skipped (kind DisabledTest), and say in your comments that you did:";

            foreach (string what in Compared.NotCompared)
            {
                yield return $"- {what}";
            }
        }
    }
}
