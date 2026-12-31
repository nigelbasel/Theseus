using Theseus.App.ViewModels;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Model.Terminal;

namespace Theseus.Tests.Performance;

/// <summary>The states of a project a user meets seldom: something in it waits, was refused, or is still running once it is stopped.</summary>
internal sealed class ProjectStates(StagedShell staged, PanelStates panels)
{
    /// <summary>Every state, by name.</summary>
    public static IReadOnlyDictionary<string, Func<ProjectStates, object>> All { get; } = new Dictionary<string, Func<ProjectStates, object>>(StringComparer.Ordinal)
    {
        ["criteria waiting on people"] = states => states.CriteriaWaiting(),
        ["a report after the one accepted"] = states => states.LaterReport(),
        ["a step sent back"] = states => states.StepSentBack(),
        ["a stopped project's card still running"] = states => states.StillRunning(),
        ["a narrow project window"] = states => states.Narrow(),
        ["a project's own window"] = states => states.OwnWindow(),
        ["a start refused"] = states => states.StartRefused(),
    };

    private ShellViewModel Shell => staged.Shell;

    private ProjectCardViewModel Project => Shell.Board.ProjectCards.First();

    private WorkstreamCardViewModel[] Members =>
        [.. Shell.Board.Cards.Where(card => !card.Workstream.IsArchived && card.Workstream.Project == Project.Name)];

    // One in the phase under way that waits on another team, and one in the next that waits on the user.
    private object CriteriaWaiting()
    {
        string file = Path.Combine(staged.Fixture.Settings.Settings.ProjectsFolder, Project.Name, "project.md");
        string[] phases = File.ReadAllText(file).Split("- [ ] A criterion.\n");
        File.WriteAllText(file, $"{phases[0]}- [ ] A criterion.\n  Waiting: on the gateway team: the answers\n{phases[1]}- [ ] A criterion.\n  Waiting: owner: decide the size\n"
            + string.Join("- [ ] A criterion.\n", phases[2..]));
        After(Shell.Refresh);
        object root = Open();
        staged.SettleUntil(() => Shell.ProjectView?.OtherWaits.Count > 0, "the criteria that wait");

        return root;
    }

    private object LaterReport()
    {
        panels.WireReports();
        WorkstreamCardViewModel[] members = Members;
        string report = Path.Combine(staged.Fixture.Folders.Data, "LATER.md");
        File.WriteAllText(report, "# Report\n\nDone.\n");
        staged.Links!.Add(LinkKind.HandsOver, members[0].Key, members[1].Key);
        string link = staged.Links.Add(LinkKind.ReportsBack, members[1].Key, members[0].Key, report).Link!.Id;
        staged.Links.Report(members[1].Key, "session", [link], report, "Done.", "done");
        staged.Links.Confirm(link);
        staged.Fixture.Clock.UtcNow = staged.Fixture.Clock.UtcNow.AddMinutes(1);
        staged.Links.Report(members[1].Key, "session", [link], report, "Done again.", "done");
        After(Shell.Refresh);

        return Open();
    }

    private object StepSentBack()
    {
        WorkstreamCardViewModel card = Members[0];
        new SentBackBook(Path.Combine(staged.Fixture.Folders.Data, "sent-back.json"), Path.Combine(staged.Fixture.Folders.Data, "sent-back.history.jsonl"))
            .Add(new SentBack(card.Key, "report", "It names no test.", staged.Fixture.Clock.UtcNow));
        panels.WireReports();
        Open();

        return After(() => Shell.ProjectView!.IsMeasures = true);
    }

    private object StillRunning()
    {
        Start(Members[0]);
        Shell.ConfirmProjectClose = (_, _, _) => true;
        After(() => Project.StopCommand!.Execute(null));

        return After(Shell.Refresh);
    }

    private object Narrow()
    {
        Open();
        After(() => Shell.ProjectView!.PaneFits(false));

        return After(() => Shell.ProjectView!.Select(Shell.ProjectView.Phases[0].Objectives[0]));
    }

    private object OwnWindow()
    {
        WorkstreamCardViewModel card = Members[0];
        staged.Fixture.Ran(card.Key, WindowGroupName.ForProject(staged.Fixture.Settings.Settings.TerminalWindowName, Project.Name));
        Start(card);
        Open();

        return After(Shell.Refresh);
    }

    // Its row names a repo there is no clone of.
    private object StartRefused()
    {
        staged.Fixture.Settings.Settings = staged.Fixture.Settings.Settings with
        {
            ClonesFolder = staged.Fixture.Folders.Reports,
            WorktreesFolder = staged.Fixture.Folders.Reports,
        };

        return After(() => Shell.StartCardCommand.Execute(Members[0]));
    }

    private void Start(WorkstreamCardViewModel card) => After(() =>
    {
        string session = Guid.NewGuid().ToString();
        card.Workstream = card.Workstream with { LastSessionId = session };
        Shell.Board.Persist(card);
        staged.Fixture.InstallHook();
        staged.Fixture.Live(session, "waiting", staged.Fixture.Clock.UtcNow.AddMinutes(-5));
        Shell.Refresh();
    });

    private object Open() => After(() => Project.OpenCommand!.Execute(null));

    private object After(Action step)
    {
        staged.Window.Run(step);
        staged.Settle();

        return Shell;
    }
}
