namespace Theseus.Model.Locks;

/// <summary>How one test ended.</summary>
public enum TestOutcome
{
    /// <summary>It ran and passed.</summary>
    Passed,

    /// <summary>It ran and failed, or could not finish.</summary>
    Failed,

    /// <summary>It did not run.</summary>
    Skipped,
}
