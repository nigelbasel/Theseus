using Theseus.Model.Primitives;

namespace Theseus.Model.Projects;

/// <summary>Writes a project out to the file people read without Theseus.</summary>
public interface IProjectExport
{
    /// <summary>Writes it when the file differs, keeping a copy first of a file something else changed.</summary>
    ProjectExportOutcome Write(ProjectId id, string home, string text);
}
