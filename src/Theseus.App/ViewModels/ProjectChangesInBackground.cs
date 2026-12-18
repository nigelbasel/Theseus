using System.IO;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>
/// Makes a board edit's change to a project, its save and project.md's write away from the window's thread, then runs
/// what follows on it.
/// </summary>
public sealed class ProjectChangesInBackground(
    Func<string, ProjectFileReading?> readable, ProjectFileWrites writes, Func<string, Func<Action>, Task> inBackground, Action<string> shown)
{
    public async void Change(string project, Action<Project> change, Action changed, Action<Exception> failed)
    {
        if (readable(project) is not { } board)
        {
            failed(new ProjectEditRefusedException("it does not read, so Theseus cannot change it"));

            return;
        }

        await inBackground($"Saving {project}…", () =>
        {
            try
            {
                writes.Write(board, change);

                return () =>
                {
                    shown(board.Name);
                    changed();
                };
            }
            catch (Exception exception) when (exception is ProjectEditRefusedException or IOException or UnauthorizedAccessException)
            {
                return () => failed(exception);
            }
        });
    }
}
