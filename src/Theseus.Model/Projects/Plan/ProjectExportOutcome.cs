namespace Theseus.Model.Projects;

/// <summary>What writing a project out did.</summary>
public enum ProjectExportOutcome
{
    /// <summary>The file was as it should be.</summary>
    Unchanged,

    /// <summary>It was written.</summary>
    Written,

    /// <summary>Something else had changed it: a copy was kept, and it was written.</summary>
    WrittenOverAnOutsideChange,

    /// <summary>It could not be written now.</summary>
    Failed,
}
