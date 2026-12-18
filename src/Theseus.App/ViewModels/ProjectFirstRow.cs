using System.IO;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>
/// Writes a card as the first row of a new project's first objective, makes its records folder, and copies the card's
/// handoff into it.
/// </summary>
public sealed class ProjectFirstRow(IProjectReadings projects)
{
    /// <summary>Copies a card's handoff into the records folder; what went wrong, or nothing.</summary>
    public string CopyHandoff(string? handoff, string records)
    {
        if (handoff is null || !File.Exists(handoff))
        {
            return string.Empty;
        }

        try
        {
            File.Copy(handoff, Path.Combine(records, "handoff.md"), overwrite: false);

            return string.Empty;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return $" Its handoff could not be copied in: {exception.Message}";
        }
    }

    /// <summary>
    /// Adds the row with <paramref name="repos"/> and <paramref name="branch"/>, or the project's branch for it when none is
    /// given, and returns the records folder.
    /// </summary>
    public string Add(string home, string project, string key, string repos, string? branch)
    {
        ProjectFileReading reading = projects.Read(Path.GetDirectoryName(home) ?? throw new ProjectEditRefusedException($"{home} is not in a projects folder"), Path.GetFileName(home))
                                     ?? throw new ProjectEditRefusedException($"{project} has no project.md");
        ProjectFile file = reading.File ?? throw new ProjectEditRefusedException($"the new project.md does not read: {reading.Reason}");
        ProjectObjective first = file.Objectives.FirstOrDefault()
                    ?? throw new ProjectEditRefusedException("the new project.md has no objective");
        string rowBranch = string.IsNullOrWhiteSpace(branch) ? AddToProjectFlow.BranchFor(file, project) : branch.Trim();
        ProjectWorkstreamRow row = new ProjectWorkstreamRow(key, project, rowBranch, repos, 0);

        projects.Change(reading, plan => plan.AddMember(first.Number, row));

        string records = Path.Combine(home, WorkstreamArtefacts.WorkFolder, project);
        Directory.CreateDirectory(records);

        return records;
    }
}
