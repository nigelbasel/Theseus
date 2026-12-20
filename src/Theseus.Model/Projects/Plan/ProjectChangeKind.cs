namespace Theseus.Model.Projects;

/// <summary>What kind of change a project's history records.</summary>
public enum ProjectChangeKind
{
    /// <summary>Its plan was brought in from its project file.</summary>
    Imported,

    /// <summary>Its file was changed by something other than Theseus, and written back.</summary>
    ChangedOutside,

    /// <summary>It was given a new title.</summary>
    Renamed,

    /// <summary>A criterion was met.</summary>
    CriterionMet,

    /// <summary>A criterion is no longer met.</summary>
    CriterionReopened,

    /// <summary>Criteria were added.</summary>
    CriteriaAdded,

    /// <summary>What a criterion waits on changed.</summary>
    WaitingChanged,

    /// <summary>An objective was added.</summary>
    ObjectiveAdded,

    /// <summary>An objective was given a new title.</summary>
    ObjectiveRenamed,

    /// <summary>A round of requirements began.</summary>
    RoundBegan,

    /// <summary>A decision was recorded.</summary>
    DecisionRecorded,

    /// <summary>A card joined it.</summary>
    MemberAdded,

    /// <summary>A card left it.</summary>
    MemberRemoved,

    /// <summary>An objective was moved to another place.</summary>
    ObjectiveMoved,

    /// <summary>An empty objective was removed.</summary>
    ObjectiveRemoved,

    /// <summary>An objective was merged into another.</summary>
    ObjectivesMerged,

    /// <summary>A criterion was moved to another objective.</summary>
    CriterionMoved,

    /// <summary>A criterion was removed.</summary>
    CriterionRemoved,

    /// <summary>A criterion was merged into another.</summary>
    CriteriaMerged,
}
