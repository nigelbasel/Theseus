using Theseus.Infrastructure.Persistence.Projects;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Persistence.Migrations;

/// <summary>Brings every project in the projects folder into Theseus's store. Run again, it goes on where it stopped.</summary>
public sealed class ProjectsIntoStore(ProjectIntake intake)
{
    /// <summary>Brings them in, and says what became of each. One that does not come across is left as it is.</summary>
    public IReadOnlyList<string> Move(string? projectsFolder)
    {
        string folder = ProjectsFolderPath.Normalize(projectsFolder);

        if (folder.Length == 0 || !Directory.Exists(folder))
        {
            return [];
        }

        List<string> said = [];

        foreach (string home in Directory.GetDirectories(folder).Where(home => File.Exists(Path.Combine(home, ProjectFile.FileName))))
        {
            try
            {
                said.Add(intake.Take(home) is { NotMoved: { } reason } ? $"{home} was not moved: {reason}" : $"{home} was moved");
            }
            catch (ProjectEditRefusedException refused)
            {
                said.Add($"{home} was not moved: {refused.Message}");
            }
        }

        return said;
    }
}
