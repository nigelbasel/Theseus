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
    /// <summary>The brief's text.</summary>
    public string Text => string.Join(Environment.NewLine,
    [
        $"You test the change made by {Step}, pass {Pass}. You did not write it, and you change nothing in its repos.",
        string.Empty,
        "Build it and run the full test suite as the repo's AGENTS.md says, from this folder. Count the tests run and failed.",
        .. BaseLines(),
        .. ScenarioLines(),
        string.Empty,
        "When done, call record_tests once, with: the commit you tested (git rev-parse HEAD); tests run; every test "
        + "that failed, counted in failed; those that pass on the base commit, in failures, by full name with their message; those that "
        + "fail there too, in failing_on_base, by full name with their error; the base commit, when any failed; and for each hidden scenario only its name, pass or fail, and one line of "
        + "reason. Then stop.",
    ]);

    private IEnumerable<string> BaseLines() =>
    [
        "A failing test counts against the step only if it passes without the step's change. So run each failing test by itself on the step's base commit:",
        $"- The base commit is {(BaseBranch.Length == 0 ? "git merge-base of HEAD and the branch this one was made from" : $"git merge-base HEAD origin/{BaseBranch}")}. "
        + "If that is HEAD itself, the change has landed: use the commit before the step's first.",
        "- Check it out, detached, in the scratch worktree whose folder the THESEUS_SCRATCH variable holds, and build and run there. Never check anything out in this folder.",
        "- Run it there up to three times. One failure is enough: a test that fails only at times fails there too.",
        "- If the base commit cannot be built or run, say why in base_not_run; the failures then count against the step.",
    ];

    private IEnumerable<string> ScenarioLines() => ResultsFile.Length == 0
        ? ["This project has no holdout folder, so there are no hidden scenarios to run."]
        :
        [
            $"Then run the hidden scenarios in the holdout {VerifierBrief.ChecksMarker} {StepName}; the step's spec is in {RecordsFolder}.",
            "Read the scenarios with the file tools; run builds and tests from this folder, never from inside the holdout.",
            "If no scenario names the step, say so in place of the verdicts.",
            $"Write the details, steps and observations to {ResultsFile}.",
        ];
}
