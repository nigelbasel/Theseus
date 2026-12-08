using Theseus.Model.Diagnostics;

namespace Theseus.Tests.Performance;

/// <summary>Keeps each pass a step timer logs, for a measurement to report or a budget to check.</summary>
internal sealed class RecordingStepLog : IStepLog
{
    public List<string> Passes { get; } = [];

    /// <summary>Each pass's steps, as timed.</summary>
    public List<IReadOnlyList<StepTime>> Steps { get; } = [];

    /// <summary>Every step and nested step, as timed.</summary>
    public List<StepTime> Nested { get; } = [];

    public void Step(string? pass, StepTime step) => Nested.Add(step);

    public void Pass(string pass, TimeSpan took, IReadOnlyList<StepTime> steps)
    {
        Passes.Add($"{pass} took {took.TotalMilliseconds:0} ms: {string.Join(", ", steps.Select(step => $"{step.Name} {step.Took.TotalMilliseconds:0}"))}");
        Steps.Add(steps);
    }

    public void Stall(TimeSpan lag, StepTime? step)
    {
    }
}
