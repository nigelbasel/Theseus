namespace Theseus.Model.Locks;

/// <summary>How one test ended; one that could not finish failed.</summary>
public enum TestOutcome
{
    Passed,
    Failed,
    Skipped,
}
