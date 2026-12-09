namespace Theseus.Tests.Performance;

/// <summary>The budgets a soak run holds Theseus to, and which one each measure is judged by.</summary>
internal static class SoakBudgets
{
    /// <summary>A tool call's answer.</summary>
    public static readonly TimeSpan Tool = TimeSpan.FromSeconds(2);

    /// <summary>A lock call's answer, and a grant after a release.</summary>
    public static readonly TimeSpan Lock = TimeSpan.FromSeconds(5);

    /// <summary>One operation on the window's thread.</summary>
    public static readonly TimeSpan Window = SoakBoard.Budget;

    /// <summary>The budget a measure is judged by; none for one that is only reported.</summary>
    public static TimeSpan? For(string measure) =>
        measure.StartsWith("tool", StringComparison.Ordinal) ? Tool
        : measure.StartsWith("lock", StringComparison.Ordinal) || measure.StartsWith("grant", StringComparison.Ordinal) ? Lock
        : measure == "window hold" ? Window
        : null;
}
