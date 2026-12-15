using Theseus.Model.Primitives;

namespace Theseus.Model.Projects;

/// <summary>Brings a project in from the project file in its home folder.</summary>
public interface IProjectImport
{
    /// <summary>Reads the file there, or says why it could not be brought in.</summary>
    /// <param name="home">The home folder.</param>
    /// <param name="id">The id the project takes.</param>
    ImportedProject Import(string home, ProjectId id);
}
