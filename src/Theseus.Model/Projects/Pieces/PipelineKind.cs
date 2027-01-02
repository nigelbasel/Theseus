namespace Theseus.Model.Projects;

/// <summary>The pipelines a project objective's workstreams can run (method/pipelines).</summary>
public enum PipelineKind
{
    /// <summary>research, spec, plan, implement, verify, review, compound.</summary>
    Feature,

    /// <summary>reproduce, rule, fix, verify, review when the rule stage ran, compound.</summary>
    Bug,

    /// <summary>Ad hoc work: one stage, no gates.</summary>
    Freeform,
}
