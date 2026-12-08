namespace Theseus.Model.Projects;

/// <summary>Whether a project runs, is stopping, or is stopped.</summary>
public enum ProjectStandingKind
{
    /// <summary>Not stopped.</summary>
    Running,

    /// <summary>Not stopped, with some of its cards' sessions still starting.</summary>
    Starting,

    /// <summary>Stopped, with some of the sessions it stopped still handing over.</summary>
    Stopping,

    /// <summary>Stopped, with every session it stopped ended.</summary>
    Stopped,
}
