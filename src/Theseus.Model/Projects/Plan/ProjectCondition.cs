namespace Theseus.Model.Projects;

/// <summary>Whether Theseus has a project's plan.</summary>
public enum ProjectCondition
{
    /// <summary>It has.</summary>
    Loaded,

    /// <summary>Its stored plan does not read.</summary>
    Unreadable,

    /// <summary>Its project file could not be brought in.</summary>
    NotMoved,
}
