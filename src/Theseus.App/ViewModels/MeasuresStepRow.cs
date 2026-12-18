using System.Globalization;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>One step on the Measures tab.</summary>
public sealed record MeasuresStepRow
{
    /// <summary>A step's figures in words.</summary>
    public MeasuresStepRow(StepMeasures step)
    {
        ArgumentNullException.ThrowIfNull(step);

        Step = step.Objective is null ? step.Step : $"{step.Objective} {step.Step}";
        Passes = step.CameRight is { } right ? Number(right.Pass)
            : step.Passes.Count == 0 ? "not checked"
            : $"not yet, after {Number(step.Passes.Count)}";
        Findings = step.Findings.Words;
        Failures = string.Join(", ", step.Passes.Select(pass => Number(pass.Failures)));
        SentBack = step.SentBack.Count == 0
            ? "0"
            : $"{Number(step.SentBack.Count)}: {string.Join("; ", step.SentBack.Select(sent => $"{sent.What}, {sent.Reason}"))}";
    }

    public string Step { get; }

    public string Passes { get; }

    public string Findings { get; }

    public string Failures { get; }

    public string SentBack { get; }

    /// <summary>The row as a screen reader says it.</summary>
    public string Spoken => $"{Step}: passes to come right {Passes}, findings {Findings}, "
                            + $"failures in each pass {(Failures.Length == 0 ? "none" : Failures)}, sent back {SentBack}";

    private static string Number(int count) => count.ToString("N0", CultureInfo.InvariantCulture);
}
