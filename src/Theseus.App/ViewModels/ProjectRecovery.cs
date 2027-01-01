using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>What the owner can do about a project whose stored plan does not read.</summary>
/// <param name="projects">The projects.</param>
/// <param name="offThread">Runs work off the window's thread, naming it on the busy line, and does what it gives back.</param>
/// <param name="readAgain">Has a project read again.</param>
/// <param name="say">Tells the owner what came of it.</param>
public sealed class ProjectRecovery(IProjectReadings projects, Func<string, Func<Action>, Task> offThread, Action<string> readAgain, Action<string> say)
{
    /// <summary>What its card says.</summary>
    public const string Face = "Its plan cannot be read";

    /// <summary>Offers the ways back on a project's card, or takes them off one that needs none.</summary>
    /// <param name="card">Its card.</param>
    /// <param name="reading">The project as read.</param>
    public void Offer(ProjectCardViewModel card, ProjectFileReading reading)
    {
        card.RetryCommand ??= new Command(_ => readAgain(reading.Name));
        card.RestoreBackupCommand ??= new Command(_ => Try(reading, projects.RestoreBackup, "went back to its last backup"));
        card.ImportAgainCommand ??= new Command(_ => Try(reading, projects.ImportAgain, "was brought in again from its project.md"));
        card.NeedsRecovery = reading.Condition == ProjectCondition.Unreadable;
    }

    private async void Try(ProjectFileReading reading, Action<ProjectFileReading> recover, string done) => await offThread($"Bringing back {reading.Name}'s plan…", () =>
    {
        try
        {
            recover(reading);

            return () =>
            {
                say($"{reading.Name} {done}.");
                readAgain(reading.Name);
            };
        }
        catch (ProjectEditRefusedException refused)
        {
            return () => say($"{reading.Name} is as it was: {refused.Message}.");
        }
    });
}
