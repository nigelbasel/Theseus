namespace Theseus.Model.Projects;

/// <summary>
/// The fixed brief of a coding step's Review card for one pass. Whatever the step's own brief, every review covers the
/// readability checks, each with its own kind, so they can be counted.
/// </summary>
/// <param name="Step">The step's title.</param>
/// <param name="RecordsFolder">The step's folder in the project home, where its brief and spec are.</param>
/// <param name="BaseBranch">The branch the step's branch was made from, or empty when the project names none.</param>
/// <param name="Pass">The pass's number.</param>
/// <param name="Open">The earlier findings not yet seen fixed, which this pass looks at again.</param>
/// <param name="CodingRules">The coding rules of the method in use, given whole.</param>
public sealed record ReviewBrief(string Step, string RecordsFolder, string BaseBranch, int Pass, IReadOnlyList<CheckFinding> Open,
    string CodingRules)
{
    /// <summary>The spec the owner accepted.</summary>
    public SpecForReview Spec { get; init; } = SpecForReview.None;

    /// <summary>The file its accepted text is in: a whole spec would not fit on the command line that starts the reviewer.</summary>
    public string SpecFile { get; init; } = string.Empty;

    /// <summary>What Theseus found when it compared the test files, or null when it did not look.</summary>
    public ComparedTests? ComparedTests { get; init; }

    /// <summary>The brief's text.</summary>
    public string Text => string.Join(Environment.NewLine,
    [
        $"You review the change made by {Step}, pass {Pass}. You did not write it, and you change nothing: you only read and report.",
        string.Empty,
        $"Its brief and spec are in {RecordsFolder}. Read the repo's AGENTS.md and the reviewer rubric it names.",
        BaseBranch.Length == 0
            ? "Review the diff of this branch against the branch it was made from (git merge-base with it)."
            : $"Review the diff of this branch against {BaseBranch} (git diff $(git merge-base HEAD origin/{BaseBranch})).",
        Spec.InstructionWith(SpecFile),
        "Check it against the brief, the spec, the rubric and the method's coding rules, given in full below. Whatever the brief says, also check every changed file for:",
        "- clear names and structure (kind Naming);",
        "- small classes and methods (kind ClassSize);",
        "- no class split into partial files to make it shorter (kind PartialClass);",
        "- minimal comments, saying only what the code cannot (kind ExtraComment);",
        "- any comment that disagrees with the code, restates it, or records history, a decision or a plan (kind CommentDrift);",
        "- any other breach of the coding rules below, naming the rule (kind CodingRule).",
        "Then look for what the spec, or the brief where there is none, did not ask for:",
        "- a refactor it did not ask for (kind UnaskedRefactor);",
        "- a test turned off, by whatever means (kind DisabledTest);",
        "- a feature it did not ask for (kind UnaskedFeature);",
        "- code that repeats what the repo already has (kind DuplicatedCode).",
        "Also check each diagram in a changed document, and in the step's spec and report, against their text and the code (kind Diagram).",
        "Other kinds: Correctness, Design, Tests, Security, Performance, Other.",
        .. OpenLines(),
        .. TestLines(),
        .. LandedLines(),
        string.Empty,
        "When done, call record_review once, with: the commit you reviewed (git rev-parse HEAD); each finding with its kind and "
        + "a comment that says where and what to change; the ids of earlier findings you saw fixed; and your comments in full. "
        + "Report only what must change; no finding means the change is ready. Then stop.",
        string.Empty,
        "The method's coding rules, which every change keeps:",
        string.Empty,
        CodingRules,
    ]);

    private IEnumerable<string> TestLines()
    {
        if (ComparedTests is not { } compared)
        {
            yield break;
        }

        if (compared.Weakened.Count > 0)
        {
            yield return string.Empty;
            yield return "Theseus compared the test files with the commit the branch was made from, and these check less than they did. Each is a finding already, "
                + "so do not raise it. For each, read implementation.md: only when the builder's note there says the test expected the wrong thing, and it did, "
                + "give the id in accepted_test_notes with why. With no such note, or one that is wrong, leave it out and it stands:";

            foreach (CheckFinding finding in compared.Weakened)
            {
                yield return $"- {finding.Id}: {finding.Text}";
            }

            if (compared.IsCarriedOver && BaseBranch.Length > 0)
            {
                yield return $"Theseus could not compare them again. For each, if the change has landed and the test on origin/{BaseBranch} checks as much as it did "
                    + "before, put the id above in fixed_since as what, with the commit that put the test back.";
            }
        }

        if (compared.ChangedExpectations.Count > 0)
        {
            yield return string.Empty;
            yield return "These assertions expect something else than they did. Raise one (kind Tests) when what it expects now is not what the spec asks:";

            foreach (string changed in compared.ChangedExpectations)
            {
                yield return $"- {changed}";
            }
        }

        if (compared.NotCompared.Count > 0)
        {
            yield return string.Empty;
            yield return "Theseus could not compare these, so look yourself for tests deleted, loosened or skipped (kind DisabledTest), and say in your comments that you did:";

            foreach (string what in compared.NotCompared)
            {
                yield return $"- {what}";
            }
        }
    }

    private IEnumerable<string> LandedLines() => BaseBranch.Length == 0 ? []
        :
        [
            string.Empty,
            $"Before you record, run git fetch origin {BaseBranch}. If HEAD is already in it (git merge-base --is-ancestor HEAD origin/{BaseBranch}), the change has "
            + "landed and may have been put right since. Then check each finding against the file as it now stands there "
            + $"(git show origin/{BaseBranch}:<path>), and give that branch's commit in primary_commit. Raise only what still holds there; put what does not "
            + "in fixed_since, with the commit that fixed it (git log), and the id of an earlier finding in fixed too.",
        ];

    private IEnumerable<string> OpenLines()
    {
        if (Open.All(finding => finding.Kind == FindingKind.TestWeakened))
        {
            return [];
        }

        return
        [
            string.Empty,
            "Earlier passes found these. For each, put its id in fixed if it is fixed; if it still stands, raise it again as a finding:",
            .. Open.Where(finding => finding.Kind != FindingKind.TestWeakened).Select(finding => $"- {finding.Id} ({finding.Kind}): {finding.Text}"),
        ];
    }
}
