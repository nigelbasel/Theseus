namespace Theseus.Model.Projects.UseCases;

/// <summary>What a project's lead decides for a step whose review and tests did not settle.</summary>
public enum LeadChecksChoice
{
    /// <summary>Its pause ends and another pass runs, on the work as it is committed.</summary>
    RunAgain,

    /// <summary>Its pause ends and its building card works on the lead's note.</summary>
    SendBack,

    /// <summary>It stays paused, and the owner is asked to decide, in the lead's words.</summary>
    AskOwner,
}
