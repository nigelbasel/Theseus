using Theseus.Model.Locks;

namespace Theseus.Model.Projects;

/// <summary>A hidden scenario's result as its runs give it: the latest run of each of its commands.</summary>
/// <param name="Name">The scenario's name.</param>
/// <param name="Runs">Those runs.</param>
/// <param name="Replaced">How many runs of a faulty command the session replaced.</param>
public sealed record RecordedScenario(string Name, IReadOnlyList<TestRun> Runs, int Replaced)
{
    /// <summary>Whether every one of its commands passed.</summary>
    public bool Passed => Runs.All(run => run.Passed);

    /// <summary>What the user should know of the record beyond its result, or empty: a scenario may need a scratch test in the tree.</summary>
    public string Note => string.Join(", ", new[]
    {
        Runs.Any(run => run.HasUncommittedChanges) ? "with files changed from the commit" : null,
        Replaced == 0 ? null : $"after {Replaced} faulty {(Replaced == 1 ? "run was" : "runs were")} replaced",
    }.OfType<string>());

    /// <summary>The recorded result in words, such as "failed (12 run, 1 failed, exit 1)".</summary>
    public string Words => (Passed ? "passed" : $"failed ({Runs.First(run => !run.Passed).Figures})") + (Note.Length == 0 ? string.Empty : $", {Note}");
}
