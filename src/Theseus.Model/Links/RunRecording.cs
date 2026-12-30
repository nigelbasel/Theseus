namespace Theseus.Model.Links;

/// <summary>How a brief tells a checking session to run things so that Theseus records them.</summary>
public sealed record RunRecording
{
    /// <summary>The script every recorded run goes through, in Git Bash.</summary>
    public const string Script = "bash ~/.claude/bin/ndc-test-lock.sh";

    /// <summary>A run that takes no lock.</summary>
    public const string Run = "run \"<your card's title>\" \"<suite>\" --no-lock -- <command>";

    /// <summary>How to run a hidden scenario so its result is Theseus's record, and not the session's word.</summary>
    public IReadOnlyList<string> ScenarioLines =>
    [
        $"Run each command that decides a scenario through {Script}, as run \"<your card's title>\" \"scenario\" --no-lock --scenario \"<the scenario's name>\" -- <command>, "
        + "without --no-lock when it needs a lock. Theseus records the result from the exit code: 0 means passed, so wrap a command that is meant to fail as bash -c '! <command>'.",
        "Run a scenario's commands one after another: a second one started beside the first is refused. All of them must pass for it to pass.",
        "The same command run again replaces its own result, and the user is told how many runs failed before it passed. If a command was wrong, run the right one with --replaces <run>, the run the script named, before the --; the user is told a run was replaced.",
        "A step no command can decide leaves no record, and its verdict is shown as your word. Say so in its reason.",
    ];
}
