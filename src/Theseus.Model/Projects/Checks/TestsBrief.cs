using Theseus.Model.Links;

namespace Theseus.Model.Projects;

/// <summary>
/// The fixed brief of a coding step's Tests card for one pass: the full suite, each failing test again on the step's base
/// commit, then the hidden scenarios that name the step, run as a verifier runs them. Only counts and one-line verdicts go
/// back, because the building card reads them and must not learn the scenarios from them.
/// </summary>
/// <param name="Step">The step's title.</param>
/// <param name="StepName">The name scenarios check the step by in their Checks lines: its slug.</param>
/// <param name="RecordsFolder">The step's folder in the project home.</param>
/// <param name="BaseBranch">The branch the step's branch was made from, or empty when the project names none.</param>
/// <param name="ResultsFile">Where the details go, in the holdout's results folder; empty when the project has no holdout.</param>
/// <param name="Pass">The pass's number.</param>
public sealed record TestsBrief(string Step, string StepName, string RecordsFolder, string BaseBranch, string ResultsFile, int Pass)
{
    /// <summary>The step's worktree, when the card works in a copy of it; empty when the step has none to copy.</summary>
    public string CopyOf { get; init; } = string.Empty;

    /// <summary>The brief's text.</summary>
    public string Text => string.Join(Environment.NewLine,
    [
        $"You test the change made by {Step}, pass {Pass}. You did not write it, and you change nothing in its repos.",
        string.Empty,
        .. FolderLines(),
        "Build it and run the full test suite as the repo's AGENTS.md says, from this folder.",
        .. RecordedLines(),
        .. BaseLines(),
        .. ScenarioLines(),
        string.Empty,
        "When done, call record_tests once, with: the commit you tested (git rev-parse HEAD, before any base commit is checked out); tests run; every test "
        + "that failed, counted in failed; those that count against the step, in failures, by full name with their message; those that "
        + "fail on the base commit too, in failing_on_base, by full name with their error, and not in failures; the base commit, when any failed; and for each hidden scenario only its name, pass or fail, and one line of "
        + "reason. Then stop.",
    ]);

    private IEnumerable<string> FolderLines() => CopyOf.Length == 0 ? []
        :
        [
            $"This folder is your own copy of the step's worktree, {CopyOf}, at the commit to test. Build and run only here, never in the step's "
            + "worktree: its builder builds there, and your builds would lock its files.",
            "The copy holds only what git holds, so restore its packages first. If the build needs a file git does not hold, copy that file here.",
        ];

    private static IEnumerable<string> RecordedLines() =>
    [
        $"Start every test run through {RunRecording.Script}, which has Theseus record it:",
        $"- {RunRecording.Run} for a suite that needs no lock, and the same without --no-lock for one that does.",
        "- Commit nothing and change nothing before the full suite: a run with files changed or added is not counted. Take a scratch test out again first.",
        "- For a runner other than dotnet test, name the trx or JUnit XML file it writes with --results <file> before the --.",
        "- A command that breaks off stands against the result until it is run again to its end. If the command was wrong, run the right one with --replaces <run>, the run the script named, before the --.",
        "- It prints what Theseus recorded. Give those counts to record_tests: tests that ran, without those skipped. Counts that differ are refused.",
    ];

    private IEnumerable<string> BaseLines() => CopyOf.Length == 0
        ? ["Check no other commit out in this folder, which is not yours alone. For failing tests, say in base_not_run, and for failing tests and "
            + "hidden scenarios in primary_not_run, that the step has no worktree to copy."]
        :
    [
        "A failing test counts against the step only if it passes without the step's change. So run each failing test by itself on the step's base commit:",
        $"- The base commit is {(BaseBranch.Length == 0 ? "git merge-base of HEAD and the branch this one was made from" : $"git merge-base HEAD origin/{BaseBranch}")}. "
        + "If that is HEAD itself, the change has landed: use the commit before the step's first.",
        "- Note the commit you tested, then check the base commit out in this folder (git -c core.longpaths=true checkout --detach) and build it.",
        "- Run the test there up to three times. One failure is enough: a test that fails only at times fails there too.",
        .. PrimaryLines(),
        "- Then check the commit you tested out again and build it, before going on.",
        "- If the base commit cannot be built or run, say why in base_not_run; the failures then count against the step.",
    ];

    private IEnumerable<string> PrimaryLines() => BaseBranch.Length == 0 ? []
        :
        [
            $"- A test that fails on the base commit may have been put right since. Run each on the primary as it now stands: git fetch origin {BaseBranch}, then "
            + $"check origin/{BaseBranch} out in this folder the same way and build it. Give its commit in primary_commit. A test that passes there goes in fixed_since, with "
            + "the commit that fixed it (git log), and not in failing_on_base or failures.",
            $"- If the commit you tested is already in origin/{BaseBranch} (git merge-base --is-ancestor), the step has landed: do the same with every failing test, and with "
            + "every hidden scenario that fails. A scenario that passes there has passed; say so in its reason, with that commit, and leave it out of fixed_since.",
            $"- If origin/{BaseBranch} cannot be built or run, or any of what failed cannot be run there, say why in primary_not_run, and give "
            + "no primary_commit and nothing in fixed_since.",
        ];

    private IEnumerable<string> ScenarioLines() => ResultsFile.Length == 0
        ? ["This project has no holdout folder, so there are no hidden scenarios to run."]
        :
        [
            $"Then run the hidden scenarios in the holdout {VerifierBrief.ChecksMarker} {StepName}; the step's spec is in {RecordsFolder}.",
            "Read the scenarios with the file tools; run builds and tests from this folder, never from inside the holdout.",
            .. new RunRecording().ScenarioLines,
            "If no scenario names the step, say so in place of the verdicts.",
            $"Write the details, steps and observations to {ResultsFile}.",
        ];
}
