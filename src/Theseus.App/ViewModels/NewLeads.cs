using System.IO;
using Theseus.Model.Domain;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>Makes the card that leads a project with no workstream, and writes its row, as one press: a project gets one lead however often it is started.</summary>
/// <param name="cards">Makes the card.</param>
/// <param name="projects">The project files.</param>
/// <param name="now">The time now.</param>
/// <param name="made">Given the lead on the board and why its row could not be written, or null when it was.</param>
public sealed class NewLeads(NewCards cards, IProjectReadings projects, Func<DateTimeOffset> now, Action<NewLead> made)
{
    /// <summary>Makes the lead of <paramref name="project"/>, whose files are in <paramref name="home"/>.</summary>
    public Task Make(string project, string title, string home)
    {
        ProjectLeadCard lead = ProjectLeadCard.For(title.Length > 0 ? title : project, home);
        string? notAdded = null;

        return cards.Make($"lead:{project}", new SessionPlan(0, lead.Title, ProjectCardViewModel.NoColour, lead.WorkingDirectory, [],
                null, now().ToLocalTime().ToString("s"), lead.Prompt),
            card => made(new NewLead(card, project, home, notAdded)),
            first: () => RefuseASecond(project, home),
            written: key => notAdded = WhyNotAdded(project, home, key));
    }

    // Read from the file, since the board may not have read the row a lead made a moment ago was given.
    private void RefuseASecond(string project, string home)
    {
        if (projects.Read(Path.GetDirectoryName(home) ?? home, Path.GetFileName(home))?.File is { Workstreams.Count: > 0 })
        {
            throw new ProjectEditRefusedException($"{project} already has a workstream");
        }
    }

    private string? WhyNotAdded(string project, string home, string lead)
    {
        try
        {
            new ProjectFirstRow(projects).Add(home, project, lead, ProposalRow.ReadOnlyRepos, null);

            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ProjectEditRefusedException)
        {
            return exception.Message;
        }
    }
}
