using Theseus.Infrastructure.Persistence.Projects;
using Theseus.Model.Diagnostics;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Persistence.Migrations;

/// <summary>Brings every project in the projects folder into Theseus's store. Run again, it goes on where it stopped.</summary>
public sealed class ProjectsIntoStore(ProjectIntake intake)
{
    /// <summary>Brings them in. One that does not come across is left as it is, and listed with the reason.</summary>
    public void Move(string? projectsFolder)
    {
        string folder = ProjectsFolderPath.Normalize(projectsFolder);

        if (folder.Length == 0 || !Directory.Exists(folder))
        {
            return;
        }

        foreach (string home in Directory.GetDirectories(folder).Where(home => File.Exists(Path.Combine(home, ProjectFile.FileName))))
        {
            try
            {
                ListedProject project = intake.Take(home);
                TheseusLog.Information("Project {Home}: {Outcome}", home, project.NotMoved is { } reason ? $"not moved: {reason}" : "moved");
            }
            catch (ProjectEditRefusedException refused)
            {
                TheseusLog.Error(refused, "Project {Home} was not moved", home);
            }
        }
    }
}
