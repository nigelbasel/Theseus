namespace Theseus.Model.Guards;

/// <summary>
/// The guards Theseus ships, so a new machine gets every one from Options without copying anything by hand
/// .
/// </summary>
public static class GuardCatalog
{
    /// <summary>Keeps implementing sessions out of every project's holdout folder.</summary>
    public static GuardDefinition Holdout { get; } = new(
        "holdout guard",
        "Keeps implementing sessions out of every project's holdout folder.",
        new GuardFile("holdout-guard.js", "Theseus.Model.Holdout.holdout-guard.js"),
        [],
        [],
        guard => HoldoutGuardProof.Run(guard));

    /// <summary>Refuses what only the owner does to a trunk and its pull requests, and asks him before a branch is deleted.</summary>
    public static GuardDefinition Trunk { get; } = new(
        "trunk guard",
        "Refuses what only you do to a trunk and its pull requests: merging, approving, abandoning, and pushing to main, master or trunk. Asks you before a branch is deleted or force-pushed.",
        new GuardFile("trunk-guard.js", "Theseus.Model.Guards.trunk-guard.js"),
        [],
        [],
        guard => CommandGuardProof.Run(guard, new CommandGuardCheck(
            "git push origin main", "a push to main",
            "git push origin feature/check", "a push of a workstream branch",
            new Dictionary<string, string>())));

    /// <summary>
    /// Refuses container-backed test runs and solution builds that do not go through the machine-wide lock. The lock
    /// script it sends sessions to, and the command classes it and Theseus both read, are installed beside it. Checked
    /// against an address where no Theseus listens.
    /// </summary>
    public static GuardDefinition TestsLock { get; } = new(
        "tests-lock guard",
        "Refuses container-backed test runs, compose builds and solution builds that do not go through the machine-wide lock, so two sessions never starve each other. Its lock script and the command classes that say what each command needs are installed beside it.",
        new GuardFile("ndc-test-lock-guard.js", "Theseus.Model.Locks.ndc-test-lock-guard.js"),
        [new GuardFile("ndc-test-lock.sh", "Theseus.Model.Locks.ndc-test-lock.sh"), new GuardFile("command-classes.json", "Theseus.Model.Locks.command-classes.json")],
        ["Bash", "PowerShell"],
        guard => CommandGuardProof.Run(guard, new CommandGuardCheck(
            "dotnet test Sample.Api.Tests", "a container-backed test run outside the lock",
            "dotnet test Sample.UnitTests", "a unit test run",
            new Dictionary<string, string> { ["THESEUS_LOCKS_URL"] = "http://localhost:1/locks" })));

    /// <summary>
    /// Holds a session's push that carries a key, token or connection string until the owner answers, naming each file
    /// and line. Only sessions' commands reach it, so the owner's own pushes are never checked.
    /// </summary>
    public static GuardDefinition Secrets { get; } = new(
        "secrets guard",
        "Holds a session's push that carries a key, token or connection string, .env, .mcp.json and .claude files included, and names the file and line; you can answer to push anyway. Your own pushes are not checked.",
        new GuardFile("secrets-guard.js", "Theseus.Model.Guards.secrets-guard.js"),
        [],
        ["Bash", "PowerShell"],
        guard => CommandGuardProof.Run(guard, new CommandGuardCheck(
            "git -C planted push origin work", "a push carrying a planted test token",
            "git -C clean push origin work", "a push of an ordinary change",
            new Dictionary<string, string>(),
            "ask",
            new GuardFile("secrets-guard-fixture.js", "Theseus.Model.Guards.secrets-guard-fixture.js").Text)));

    /// <summary>Every guard, in the order Options shows them.</summary>
    public static IReadOnlyList<GuardDefinition> All { get; } = [Holdout, Trunk, TestsLock, Secrets];
}
