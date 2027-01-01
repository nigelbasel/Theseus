using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Diagnostics;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Model.Questions;
using Theseus.Model.Settings;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Performance;

/// <summary>
/// The window never freezes: a refresh in the background holds the window's thread for no more than the budget at any
/// step, over a board shaped as one is after weeks of projects. The budget is 100 ms on the machine that recorded
/// budgets.json, as much more as its calibration is slower, and on another machine, such as a CI runner, it catches only
/// a slowdown several times over.
/// </summary>
[TestFixture]
[NonParallelizable]
public class WindowThreadBudgetTests
{
    private const double BudgetMilliseconds = 100;
    private const string ReadSuffix = " (read)";
    private const string Total = "on the window's thread";

    private SyntheticDataFolder _fixture = null!;
    private StagedShell _shell = null!;
    private double _allowed;
    private IReadOnlyList<StepTime> _nested = [];

    [OneTimeSetUp]
    public void Build()
    {
        _fixture = SyntheticDataFolder.CreateWithVerifiers();
        _shell = new StagedShell(_fixture.Paths);
        _shell.Shell.ReadOffThread = (_, read) => Task.Run(read);
        RunASessionOnEachLiveCard();
        LookAfterIdleSessions();
        _allowed = Allowed();
    }

    [OneTimeTearDown]
    public void Finish()
    {
        _shell.Dispose();
        _fixture.Dispose();
    }

    [Test]
    public void EveryStepOfABackgroundRefresh_HoldsTheWindowsThread_NoLongerThanTheBudget()
    {
        IReadOnlyList<StepTime> steps = FastestOfThreeBackgroundPasses();
        List<StepTime> held = [.. steps.Where(step => !step.Name.EndsWith(ReadSuffix, StringComparison.Ordinal) && step.Name != Total)];

        TestContext.Out.WriteLine($"Allowed {_allowed:0} ms: {string.Join(", ", steps.Select(step => $"{step.Name} {step.Took.TotalMilliseconds:0}"))}");
        TestContext.Out.WriteLine($"Within them: {string.Join(", ", _nested.Where(step => step.Name.Contains('›')).GroupBy(step => step.Name).Select(group => $"{group.Key} {group.Min(step => step.Took.TotalMilliseconds):0}"))}");

        Assert.That(held.Where(step => step.Took.TotalMilliseconds > _allowed).Select(step => $"{step.Name} {step.Took.TotalMilliseconds:0} ms"),
            Is.Empty, $"each step may hold the window's thread for {_allowed:0} ms");
    }

    [Test]
    public void ACommandsRefresh_GivesTheWindowBack_WithinTheBudget()
    {
        double fastest = double.MaxValue;

        for (int press = 0; press < 3; press++)
        {
            Stopwatch held = Stopwatch.StartNew();
            _shell.Window.Run(_shell.Shell.Refresh);
            fastest = Math.Min(fastest, held.Elapsed.TotalMilliseconds);
            RunABackgroundPass();
        }

        Assert.That(fastest, Is.LessThanOrEqualTo(_allowed), "a command's refresh reads in the background, after the command has returned");
    }

    [Test]
    public void TheLooksOverProjects_HoldTheWindowsThread_NoLongerThanTheBudget()
    {
        List<Link> accepted = [.. _fixture.Keys.Except(_fixture.LiveKeys).Select(key => new Link($"lk-{key}", LinkKind.ReportsBack, key, "lead",
            _shell.Fixture.Clock.UtcNow, Link.MadeOnTheBoard, "REPORT.md", _shell.Fixture.Clock.UtcNow))];
        List<string> projects = [.. Enumerable.Range(0, SyntheticDataFolder.ProjectCount).Select(project => $"project-{project}")];
        BoardSnapshotSource snapshots = new();
        _shell.Shell.Snapshots = snapshots;
        MemorySettingsStore settings = _shell.Fixture.Settings;
        TheseusSettings before = settings.Settings;
        settings.Settings = before with
        {
            ProjectBranchRules = projects.ToDictionary(project => project, project =>
                new ProjectBranchGrant(_shell.Fixture.Clock.UtcNow, _shell.Shell.ProjectReadingOf(project)?.File?.PrimaryBranch ?? string.Empty)),
        };
        RunABackgroundPass();
        List<ProjectFile> underWay = [.. projects.Select(UnderWay)];
        double clearing = double.MaxValue;
        double unattended = double.MaxValue;
        int asked = 0;
        int told = 0;

        try
        {
            ProjectWatchShell watched = new BoardWatch(_shell.Shell, _shell.Fixture.Stores, snapshots, settings, () => accepted, () => projects).Shell with
            {
                Projects = () => underWay,
                LeadOfProject = file => $"lead-of-{file.Name}",
                IsHeld = _ => false,
                IsRunning = _ => false,
                TellLead = (_, _) => told++,
                OffThread = (_, _) =>
                {
                    asked++;

                    return Task.CompletedTask;
                },
            };
            UnattendedWork unattendedWork = new(watched);

            for (int look = 0; look < 4; look++)
            {
                Stopwatch held = Stopwatch.StartNew();
                _shell.Window.Run(() => _ = new MergedWorkClearUp(watched).Look());
                clearing = Math.Min(clearing, held.Elapsed.TotalMilliseconds);
                held.Restart();
                _shell.Window.Run(unattendedWork.Look);

                // The first look finds nothing lasting, so it does less than the others.
                unattended = look == 0 ? unattended : Math.Min(unattended, held.Elapsed.TotalMilliseconds);
            }
        }
        finally
        {
            settings.Settings = before;
            _shell.Shell.Snapshots = null;
        }

        TestContext.Out.WriteLine($"Allowed {_allowed:0} ms: merged work {clearing:0.0}, unattended work {unattended:0.0}, over {snapshots.Current.Cards.Count} cards");
        Assert.That(asked, Is.EqualTo(4), "each look found finished cards to ask git about");
        Assert.That(told, Is.EqualTo(SyntheticDataFolder.ProjectCount), "each project had a criterion nobody works on");
        Assert.That(clearing, Is.LessThanOrEqualTo(_allowed), "merged work");
        Assert.That(unattended, Is.LessThanOrEqualTo(_allowed), "criteria nobody works on");
    }

    [Test]
    public void AnEditToAProject_GivesTheWindowBack_WhileItsChangeIsStillToBeMade()
    {
        WorkstreamCardViewModel card = _shell.Shell.Board.Cards.First(each => each.Workstream.Project is not null && each.RemoveFromProjectCommand is not null);
        TaskCompletionSource<Action> neverMade = new();
        _shell.Shell.ReadOffThread = (_, _) => neverMade.Task;
        Stopwatch held = Stopwatch.StartNew();

        try
        {
            _shell.Window.Run(() => card.RemoveFromProjectCommand!.Execute(null));
        }
        finally
        {
            held.Stop();
            _shell.Shell.ReadOffThread = (_, read) => Task.Run(read);
            neverMade.SetResult(() => { });
            _shell.Settle();
        }

        Assert.That(held.Elapsed.TotalMilliseconds, Is.LessThanOrEqualTo(_allowed),
            "the change, its save and project.md's write happen away from the window's thread");
    }

    [Test]
    public void WhatABackgroundRefreshRead_IsAppliedOnTheThreadThatRunsTheWindow()
    {
        ConcurrentBag<int> appliedOn = [];
        _shell.Shell.ReadOffThread = (_, read) => Task.Run(() =>
        {
            Action apply = read();

            return (Action)(() =>
            {
                appliedOn.Add(Environment.CurrentManagedThreadId);
                apply();
            });
        });

        try
        {
            RunABackgroundPass();
        }
        finally
        {
            _shell.Shell.ReadOffThread = (_, read) => Task.Run(read);
        }

        Assert.That(appliedOn, Is.Not.Empty.And.All.EqualTo(Environment.CurrentManagedThreadId));
    }

    [Test]
    public void ARefreshWithNothingChanged_TellsTheWindowNothing_SoItDrawsNothingAgain()
    {
        RunABackgroundPass();
        List<string> told = [];
        Dictionary<INotifyPropertyChanged, PropertyChangedEventHandler> heard = [];

        foreach (INotifyPropertyChanged shown in Shown())
        {
            heard[shown] = (_, change) => told.Add($"{shown.GetType().Name}.{change.PropertyName}");
            shown.PropertyChanged += heard[shown];
        }

        RunABackgroundPass();

        foreach ((INotifyPropertyChanged shown, PropertyChangedEventHandler handler) in heard)
        {
            shown.PropertyChanged -= handler;
        }

        Assert.That(told.CountBy(each => each), Is.Empty);
    }

    private ProjectFile UnderWay(string project) => ProjectFileReader.Read(project,
        _shell.Shell.ProjectReadingOf(project)!.Text!.Replace(".1: Something", ".1: Something (Under way)", StringComparison.Ordinal)).File!;

    private IEnumerable<INotifyPropertyChanged> Shown() =>
        [_shell.Shell, _shell.Shell.Board, .. _shell.Shell.Board.ProjectCards, .. _shell.Shell.Board.Cards, .. _shell.Shell.Board.Cards.Select(card => card.Run)];

    // As on a board in use: most cards' sessions run, and some have a question open.
    private void RunASessionOnEachLiveCard()
    {
        bool asks = false;

        foreach (string session in _fixture.LiveKeys.Select(SyntheticDataFolder.SessionOf))
        {
            _shell.Fixture.Live(session, "idle", _shell.Fixture.Clock.UtcNow.AddMinutes(-5));
            asks = !asks;

            if (asks)
            {
                _shell.Fixture.Stores.Questions.Ask(new OwnerQuestion(session, "Which one?", IsGuess: false, _shell.Fixture.Clock.UtcNow));
            }
        }
    }

    // As the app does: the hook is in, every project is unattended, and each session has a transcript longer than is read.
    private void LookAfterIdleSessions()
    {
        _shell.Fixture.InstallHook();
        _shell.Shell.RunsChecksItself = true;
        _shell.Fixture.Settings.Settings = _shell.Fixture.Settings.Settings with
        {
            UnattendedProjects = [.. Enumerable.Range(0, SyntheticDataFolder.ProjectCount).Select(project => $"project-{project}")],
        };
        string folder = Path.Combine(_shell.Fixture.Folders.ClaudeProjects, "a-folder");
        Directory.CreateDirectory(folder);
        string said = $$$"""{"type":"assistant","timestamp":"2026-06-01T08:00:00Z","message":{"content":[{"type":"text","text":"{{{new string('x', 2000)}}}"}]}}""";
        string transcript = string.Join('\n', Enumerable.Repeat(said, 200));

        foreach (string session in _fixture.LiveKeys.Select(SyntheticDataFolder.SessionOf))
        {
            File.WriteAllText(Path.Combine(folder, $"{session}.jsonl"), transcript);
        }
    }

    private void RunABackgroundPass()
    {
        _shell.Window.RunToEnd(() => _shell.Shell.Reconcile.RunInBackground());
        _shell.Settle();
    }

    // Each step at its fastest of three passes, so a pass a busy machine disturbed does not fail it.
    private IReadOnlyList<StepTime> FastestOfThreeBackgroundPasses()
    {
        RecordingStepLog log = new();
        _shell.Shell.Steps = new StepTimer(TimeProvider.System, log);

        for (int pass = 0; pass < 3; pass++)
        {
            RunABackgroundPass();
        }

        _nested = log.Nested;

        return [.. log.Steps.SelectMany(each => each).GroupBy(step => step.Name)
            .Select(group => group.MinBy(step => step.Took)!)];
    }

    private static double Allowed()
    {
        BudgetFile? baseline = BudgetFile.Read();
        double here = Timing.Of(PerformanceMeasures.Calibration(), 9).Fastest;

        return baseline is null
            ? BudgetMilliseconds
            : WindowThreadAllowance.Allowed(BudgetMilliseconds, here, baseline.CalibrationMilliseconds, baseline.IsThisMachine);
    }
}
