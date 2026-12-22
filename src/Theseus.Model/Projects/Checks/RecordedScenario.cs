using Theseus.Model.Locks;

namespace Theseus.Model.Projects;

/// <summary>A hidden scenario's result as its runs give it: the latest run of each of its commands.</summary>
/// <param name="Name">The scenario's name.</param>
/// <param name="Runs">Those runs.</param>
public sealed record RecordedScenario(string Name, IReadOnlyList<TestRun> Runs)
{
    /// <summary>Whether every one of its commands passed.</summary>
    public bool Passed => Runs.All(run => run.Passed);

    /// <summary>The recorded result in words, such as "failed (12 run, 1 failed, exit 1)".</summary>
    public string Words => Passed ? "passed" : $"failed ({Runs.First(run => !run.Passed).Figures})";
}
