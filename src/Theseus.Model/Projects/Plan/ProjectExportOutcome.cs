namespace Theseus.Model.Projects;

/// <summary>What writing a project out did.</summary>
public enum ProjectExportOutcome
{
    /// <summary>The file was as it should be.</summary>
    Unchanged,

    Written,

    /// <summary>Something else had changed it: a copy was kept, and it was written.</summary>
    WrittenOverAnOutsideChange,

    Failed,
}
