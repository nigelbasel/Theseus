using System.Security.Cryptography;
using System.Text;
using System.Windows.Threading;
using Theseus.App.Composition;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Links;
using Theseus.Model.Locks;
using Theseus.Model.Markdown;
using Theseus.Model.Persistence;
using Theseus.Model.Projects;
using Theseus.Model.Stopping;
using Theseus.Infrastructure.Persistence.Projects;
using Theseus.Model.Proposals;
using Theseus.Model.Questions;
using Theseus.Model.Updates;
using Theseus.Tests.Windows;

namespace Theseus.Tests.Performance;

/// <summary>
/// The states whose commands are in a panel or a window: locks, reports, proposals, questions, specs, records and updates.
/// Each is wired to the shell as the app wires it, so a press does all that the app's own press does.
/// </summary>
internal sealed class PanelStates(StagedShell staged, WorkstreamCardViewModel quiet)
{
    private const string Llama = LockNames.Llama;

    /// <summary>Every state, by name.</summary>
    public static IReadOnlyDictionary<string, Func<PanelStates, object>> All { get; } = new Dictionary<string, Func<PanelStates, object>>(StringComparer.Ordinal)
    {
        ["locks held and waited for"] = states => states.Locks(),
        ["a container about to be removed"] = states => states.ContainerAboutToBeRemoved(),
        ["a report waiting"] = states => states.ReportWaiting(),
        ["a report open"] = states => states.ReportOpen(),
        ["a report being sent back"] = states => states.ReportBeingSentBack(),
        ["a report lost"] = states => states.ReportLost(),
        ["passages noted"] = states => states.PassagesNoted(),
        ["a link being added"] = states => states.LinkBeingAdded(),
        ["an update downloading"] = states => states.UpdateDownloading(),
        ["an overview to make"] = states => states.OverviewToMake(),
        ["an overview open"] = states => states.OverviewOpen(),
        ["a proposal waiting"] = states => states.ProposalWaiting(),
        ["a proposal open"] = states => states.ProposalOpen(),
        ["a proposal being rejected"] = states => states.ProposalBeingRejected(),
        ["a spec open"] = states => states.SpecOpen(),
        ["a spec being sent back"] = states => states.SpecBeingSentBack(),
        ["a piece's records open"] = states => states.RecordsOpen(),
        ["a question waiting"] = states => states.QuestionWaiting(),
        ["a question being answered"] = states => states.QuestionBeingAnswered(),
        ["an update offered"] = states => states.UpdateOffered(),
        ["a damaged file"] = states => states.DamagedFile(),
        ["the method window"] = _ => new MethodWindowModel().Model,
    };

    private ShellViewModel Shell => staged.Shell;

    private string Data => staged.Fixture.Folders.Data;

    private object Locks()
    {
        LockBook book = new(new LockStateStore(Path.Combine(Data, "locks.json")), new LockHistory(Path.Combine(Data, "locks-history.jsonl")),
            new AlwaysAlive(), staged.Fixture.Clock);

        foreach (string who in new[] { "holder", "first", "second", "third" })
        {
            book.Request(new LockRequest(Llama, who, "work", HoldMode.Session, $@"C:\work\{who}") { SessionId = who });
        }

        book.Rule(new ResourceRule(ResourceTable.CpuBuild, 3, [], "measured"), "holder");
        LocksViewModel locks = new(book, () => staged.Fixture.Clock.UtcNow, containers: new OneContainer()) { Settings = staged.Fixture.Settings, IsOpen = true };
        // Its containers are read in the background, and shown through the dispatcher of the thread it was made on.
        for (int tries = 0; tries < 100 && locks.Unowned.Count == 0; tries++)
        {
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
            Thread.Sleep(20);
        }

        After(() => Shell.Locks = locks);

        return Shell;
    }

    private object ContainerAboutToBeRemoved()
    {
        Locks();
        After(() => Shell.Locks!.Unowned[0].AskRemoveCommand.Execute(null));

        return Shell;
    }

    private object ReportWaiting()
    {
        WireReports();
        Link link = MustReportBack();
        File.WriteAllText(link.Output!, "Delivers: nothing\n\n# Report\n\n## Summary\n\nDone.\n");
        staged.Links!.Report(quiet.Key, "session", [link.Id], link.Output!, "Done.", "done");
        After(() =>
        {
            Shell.Chains!.OpenCommand.Execute(null);
            Shell.SelectCardCommand.Execute(quiet);
            Shell.Refresh();
        });

        return Shell;
    }

    private object ReportOpen()
    {
        ReportWindowViewModel? opened = null;
        ReportWaiting();
        Shell.Reports!.Show = model => opened = model;
        After(() => Shell.Reports.Open(Shell.Chains!.AllLinks.Last(link => link.LatestReport is not null).Id));

        return opened!;
    }

    private object ReportBeingSentBack()
    {
        ReportWindowViewModel report = (ReportWindowViewModel)ReportOpen();
        After(() =>
        {
            report.AskSendBackCommand.Execute(null);
            report.Reason = "It names no test.";
        });

        return report;
    }

    private object ReportLost()
    {
        // Its last run is of an earlier day, and later than the link.
        DateTimeOffset now = staged.Fixture.Clock.UtcNow;
        WireReports();
        staged.Fixture.Clock.UtcNow = now.AddDays(-3);
        MustReportBack();
        staged.Fixture.Clock.UtcNow = now;
        After(() =>
        {
            staged.Fixture.RanAndCrashed(quiet.Key, now.AddDays(-2));
            File.WriteAllText(HandoffPath.For(quiet.Workstream), "# Handover\n");
            Shell.Chains!.OpenCommand.Execute(null);
            Shell.SelectCardCommand.Execute(quiet);
            Shell.Refresh();
        });

        return Shell;
    }

    private object PassagesNoted()
    {
        ReportWindowViewModel report = (ReportWindowViewModel)ReportOpen();
        After(() =>
        {
            Note(report.Notes);
            report.Notes.Sent();
            report.Notes.Show("# Report\n\nDone again.\n", isOpen: true);
            Note(report.Notes);
            report.Notes.Selected = new PassageAt("Done again.", "Report");
        });

        return report;
    }

    private static void Note(PassageNotesViewModel notes)
    {
        notes.Selected = new PassageAt("Done.", "Report");
        notes.AddCommand.Execute(null);
        notes.Unsent[0].Text = "Say how.";
        notes.Keep();
    }

    // As LinksModule wires it, with no Edge.
    private object OverviewToMake()
    {
        WireReports();
        Shell.Reports!.Overviews = new OverviewDesk(new OverviewReport(new OverviewRecordFiles()), new OverviewPdf(new NothingDrawn(), new NothingPrinted()),
            _ => false, () => DateTimeOffset.Now) { Work = Shell.BusyLine.Work };
        WorkstreamCardViewModel lead = Shell.Board.Cards.First(card => card.Workstream is { IsArchived: false, Project: not null });
        staged.Fixture.Settings.Settings = staged.Fixture.Settings.Settings with
        {
            ProjectLeads = new Dictionary<string, string> { [lead.Workstream.Project!] = lead.Key },
        };
        InAPiece();
        After(Shell.Refresh);

        return Shell;
    }

    private object OverviewOpen()
    {
        ReportWindowViewModel? opened = null;
        OverviewToMake();
        Shell.Reports!.Overviews!.Show = model => opened = model;
        After(() => Shell.ProjectView!.MakeOverviewCommand.Execute(null));
        After(() => _ = opened!.LoadAsync(_ => "# Overview\n"));

        return opened!;
    }

    private object LinkBeingAdded()
    {
        After(() => Shell.SelectCardCommand.Execute(quiet));
        After(() =>
        {
            Shell.Chains!.BeginAddLinkCommand.Execute(null);
            Shell.Chains.Target = Shell.Chains.Targets[0];
        });

        return Shell;
    }

    private object UpdateDownloading()
    {
        Offer(new OneRelease(isHeld: true));
        staged.HeldOpen = $"Downloading Theseus {OneRelease.Version}…";
        After(() => Shell.Updates!.UpdateCommand.Execute(null));

        return Shell;
    }

    private object ProposalWaiting()
    {
        ProposalBook book = new(new ProposalStateStore(Path.Combine(Data, "proposals.json")), staged.Fixture.Clock);
        string brief = Path.Combine(Data, "BRIEF.md");
        File.WriteAllText(brief, "# Brief\n\nFind out whether the cache helps.\n");
        book.Propose(quiet.Key, "session", new ProposalRequest("Cache spike", brief, false, null, "A verdict.", [], null), new ProposalCheckResult(null, []));
        staged.OffWindow.Take(book.Saves, "Saving the proposals…");
        After(() =>
        {
            Shell.Chains!.Proposals = new ProposalsViewModel(book, () => [.. Shell.Board.Cards], Shell.ReviewProposal);
            Shell.Chains.Proposals.Update();
        });

        return Shell;
    }

    private object ProposalOpen()
    {
        ProposalWindowViewModel? opened = null;
        ProposalWaiting();
        Shell.ShowProposalWindow = model => opened = model;
        After(() => Shell.Chains!.Proposals!.Pending[0].ReviewCommand.Execute(null));

        return opened!;
    }

    private object ProposalBeingRejected()
    {
        ProposalWindowViewModel proposal = (ProposalWindowViewModel)ProposalOpen();
        After(() => proposal.AskRejectCommand.Execute(null));

        return proposal;
    }

    private object SpecOpen()
    {
        WireReports();
        PieceNodeViewModel piece = InAPiece();
        SpecAtGate spec = new(Shell.ProjectView!.Name, Path.GetFileName(piece.Piece.RecordsFolder!), SpecIdentity.Hash(SpecText), SpecText, new WorkstreamSource(piece.Piece.RecordsFolder!));
        File.WriteAllText(Path.Combine(piece.Piece.RecordsFolder!, "spec.md"), SpecText);
        SpecWindowViewModel opened = Shell.SpecWindowFor(spec);
        After(() => opened.HasReadToEnd = true);

        return opened;
    }

    private const string SpecText = "# Spec\n\nThe cache is read before the store.\n";

    private object SpecBeingSentBack()
    {
        SpecWindowViewModel spec = (SpecWindowViewModel)SpecOpen();
        After(() =>
        {
            spec.AskRejectCommand.Execute(null);
            spec.Note = "It says nothing of a miss.";
        });

        return spec;
    }

    private object RecordsOpen() => new RecordsViewModel(InAPiece().Piece, null, Shell.OpenFile);

    private object QuestionWaiting()
    {
        string session = Guid.NewGuid().ToString();
        After(() =>
        {
            Shell.Chains!.WaitingForYou.Actions = new WaitingQuestionActions((key, given) => Shell.AnswerQuestion(key, given),
                key => Shell.FocusCardCommand.Execute(Shell.Board.Card(key)), _ => Shell.Questions.ClearGuess(session), new CardJump(Shell).To);
            quiet.Workstream = quiet.Workstream with { LastSessionId = session };
            Shell.Board.Persist(quiet);
            staged.Fixture.InstallHook();
            staged.Fixture.Live(session, "idle", staged.Fixture.Clock.UtcNow.AddMinutes(-5));
            staged.Fixture.Stores.Questions.Guess(new OwnerQuestion(session, "Which one?", IsGuess: true, staged.Fixture.Clock.UtcNow) { Options = ["This", "That"] });
            Shell.Refresh();
        });

        After(Shell.Refresh);

        return Shell;
    }

    private object QuestionBeingAnswered()
    {
        AnswerQuestionViewModel? asked = null;
        QuestionWaiting();
        After(() =>
        {
            Shell.AskAnswer = model =>
            {
                asked = model;

                return null;
            };
            Shell.AnswerQuestion(quiet.Key, null);
            asked!.OwnWords = "Neither.";
        });
        new PressAnswers(staged).Give();

        return asked!;
    }

    private object UpdateOffered() => Offer(new OneRelease(isHeld: false));

    private object Offer(OneRelease feed)
    {
        staged.HeldOpen = null;
        UpdateViewModel updates = new(feed, "2026.1.1.1", Path.Combine(Data, "updates"), _ => { }) { Said = Shell.Say, BusyLine = Shell.BusyLine };
        After(() => Shell.Updates = updates);
        After(() => updates.CheckNowCommand.Execute(null));

        return Shell;
    }

    private object DamagedFile()
    {
        StoreHealth health = new();
        string path = Path.Combine(Data, "duties-damaged.json");
        File.WriteAllText(path, "{ not json");
        File.WriteAllText(path + ".bak", "{}");
        GuardedFile damaged = new(path, "duties", StoreFailureMode.ReadOnly, health);
        damaged.Open(text => text.StartsWith("{}", StringComparison.Ordinal) ? text : null);
        StoreHealthViewModel notice = new(health, step => step(), (_, _, _) => true, () => { }, Shell.Say);
        After(() => health.Report(new StoreProblem(damaged, StoreProblemKind.Unreadable, "It is not JSON.")));

        return notice;
    }

    private Link MustReportBack()
    {
        string parent = OtherThan(quiet).Key;
        staged.Links!.Add(LinkKind.HandsOver, parent, quiet.Key);

        return staged.Links.Add(LinkKind.ReportsBack, quiet.Key, parent, Path.Combine(Data, "REPORT.md")).Link!;
    }

    // As LinksModule wires them.
    public void WireReports()
    {
        ChainsViewModel chains = Shell.Chains!;
        SentBackBook sentBack = new(Path.Combine(Data, "sent-back.json"), Path.Combine(Data, "sent-back.history.jsonl"));
        PassageNoteBook notes = new(Path.Combine(Data, "passage-notes.json"));
        sentBack.ReadAhead();
        notes.ReadAhead();
        staged.OffWindow.Take(sentBack.Saves, "Saving what you sent back…");
        staged.OffWindow.Take(sentBack.HistorySaves, "Saving what you sent back…");
        staged.OffWindow.Take(notes.Saves, "Saving your notes…");
        ReportDesk reports = new(new ReportDeskWiring(Shell, chains, new DiagramCheck(new NothingDrawn(), () => new DiagramStyle(DiagramTheme.Light, 1)),
            new TestRunBook(Path.Combine(staged.Fixture.Folders.Data, "test-runs.jsonl"))).Shell(), sentBack)
        {
            Notes = notes,
            AskReason = _ => "It is not needed.",
        };
        Shell.Reports = reports;
        chains.FollowBoard(Shell.Board);
        chains.OpenFile = Shell.OpenFile;
        chains.OpenReport = reports.Open;
        chains.ReportConfirmed = Shell.ReportConfirmed;
        chains.IsOwnersToAccept = reports.IsOwnersToAccept;
        chains.Decisions = chains.Decisions with
        {
            AskReason = asked => reports.AskReason(asked),
            AskForReport = new AskForReport(Shell).Of,
            SendBack = (id, reason) => _ = reports.SendBackUnread(id, reason),
        };
    }

    private PieceNodeViewModel InAPiece()
    {
        After(() => Shell.Board.ProjectCards.First().OpenCommand!.Execute(null));

        return Shell.ProjectView!.AllNodes.First(node => node.Piece is { Card: not null, RecordsFolder: not null });
    }

    private WorkstreamCardViewModel OtherThan(WorkstreamCardViewModel card) => Shell.Board.ShownCards.First(each => each != card);

    private void After(Action step)
    {
        staged.Window.Run(step);
        staged.Settle();
    }

    private sealed class AlwaysAlive : ILockLiveness
    {
        public string? StartOf(int processId) => "start";

        public bool IsSessionAlive(string sessionId) => true;
    }

    private sealed class OneContainer : ITestContainers
    {
        public IReadOnlyList<TestContainer> List() => [new("c1", "sql", "mssql", DateTimeOffset.UnixEpoch, "running")];

        public void Remove(string id)
        {
        }
    }

    private sealed class NothingDrawn : IDiagramDrawing
    {
        public Task<IReadOnlyList<DiagramDrawing>> DrawAsync(IReadOnlyList<string> diagrams, DiagramStyle style, CancellationToken cancellation) =>
            Task.FromResult<IReadOnlyList<DiagramDrawing>>([]);
    }

    private sealed class NothingPrinted : IPdfPrinting
    {
        public Task PrintAsync(string html, string pdfPath, CancellationToken cancellation) => Task.CompletedTask;
    }

    /// <summary>A release whose download lands at once, or, held, only ends when cancelled.</summary>
    private sealed class OneRelease(bool isHeld) : IReleaseFeed
    {
        public const string Version = "2099.1.1.1";
        private static readonly Uri Page = new("https://example.com/release");
        private static readonly Uri Checksums = new("https://example.com/release/sums");
        private static readonly byte[] Installer = [1, 2, 3];

        public Task<AvailableRelease?> LatestAsync(CancellationToken cancellationToken) =>
            Task.FromResult<AvailableRelease?>(new AvailableRelease(Version, Page, Checksums, Page));

        public async Task<byte[]> DownloadAsync(Uri uri, CancellationToken cancellationToken)
        {
            if (isHeld)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return uri == Checksums
                ? Encoding.ASCII.GetBytes($"{Convert.ToHexStringLower(SHA256.HashData(Installer))}  {GitHubReleaseFeed.InstallerAsset}\n")
                : Installer;
        }
    }
}
