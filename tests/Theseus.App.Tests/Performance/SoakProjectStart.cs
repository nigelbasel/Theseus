using System.Diagnostics;
using System.Windows.Threading;
using Theseus.App.Platform.Dispatching;
using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Performance;

/// <summary>
/// A project of ten cards started as it was when stopped, through the real shell on the soak's window: Start the project
/// is pressed there, and each card's terminal takes as long to open as one did on the recorded day. What the press and
/// each card's start hold on the window's thread, the window's own timing names; this measures the press to the last
/// terminal opened.
/// </summary>
internal sealed class SoakProjectStart : IDisposable
{
    public const string Project = "soak-project";

    private static readonly TimeSpan Ready = TimeSpan.FromSeconds(30);

    private readonly Dispatcher _window;
    private readonly SoakLatencies _latencies;
    private readonly TestProjectsFolder _projects = TestProjectsFolder.Create();
    private readonly IReadOnlyList<string> _keys;
    private readonly ShellFixture _fixture;
    private ProjectCardViewModel? _card;

    public SoakProjectStart(Dispatcher window, SoakLatencies latencies, int cards = 10)
    {
        _window = window;
        _latencies = latencies;
        _keys = [.. Enumerable.Range(1, cards).Select(card => $"soak-card-{card:D2}")];
        _projects.Write($"{Project}/{ProjectFile.FileName}", TestProjectsFolder.ProjectText("Soak project", body: Rows(_keys)));
        _fixture = window.Invoke(() => new ShellFixture(DateTimeOffset.UtcNow, new WpfUiDispatcher(window)));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };

        for (int card = 0; card < _keys.Count; card++)
        {
            _fixture.Card(_keys[card], card % 2 == 0 ? Guid.NewGuid().ToString() : null);
        }

        _fixture.Shell.WorktreeStarts.OffThread = (_, prepare) => Task.Run(prepare);
        _fixture.Shell.CardStarts.OffThread = (_, open) => Task.Run(open);
        _fixture.Settings.Settings = _fixture.Settings.Settings with
        {
            ProjectRunStates = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase) { [Project] = _keys },
        };
    }

    /// <summary>How long each card's terminal takes to open; unset, at once.</summary>
    public Func<TimeSpan>? TerminalTakes
    {
        get => _fixture.Processes.Takes;
        set => _fixture.Processes.Takes = value;
    }

    /// <summary>
    /// Reads the board until the project offers to start every card in its run state, so a press measures only itself.
    /// Throws when it never does.
    /// </summary>
    public async Task ReadyAsync() => _card = await StartableAsync();

    /// <summary>
    /// Presses Start the project, once ready, and waits until each card's terminal has opened; the time from the press
    /// to the last is added as <c>project start</c>. False when they did not all open within <paramref name="patience"/>.
    /// </summary>
    public async Task<bool> PressAsync(TimeSpan patience)
    {
        ProjectCardViewModel card = _card ?? await StartableAsync();
        int before = Opened();
        long pressed = Stopwatch.GetTimestamp();
        await _window.InvokeAsync(() => card.StartCommand!.Execute(null));
        bool opened = await Until(() => Opened() >= before + _keys.Count, patience);
        _latencies.Add(opened ? "project start" : "project start failed", Stopwatch.GetElapsedTime(pressed).TotalMilliseconds);

        return opened;
    }

    /// <summary>
    /// Presses Start the project every <paramref name="every"/> until <paramref name="until"/>, each time on a project
    /// of its own, since the cards one press starts stay starting with no session to answer them. Every project is built
    /// and read at once, in the warm-up, so a press holds the window only for what Start the project does. Each terminal
    /// takes 70 ms to 1.8 s to open, as they did on the recorded day. A project that never offers to start is recorded,
    /// not thrown.
    /// </summary>
    public static async Task EveryAsync(Dispatcher window, SoakLatencies latencies, TimeSpan every, DateTime until)
    {
        List<SoakProjectStart> starts = [];

        try
        {
            for (DateTime at = DateTime.UtcNow + every; at < until; at += every)
            {
                SoakProjectStart start = new(window, latencies)
                {
                    TerminalTakes = () => TimeSpan.FromMilliseconds(Random.Shared.Next(70, 1800)),
                };
                starts.Add(start);
                await start.ReadyAsync();
            }

            DateTime next = DateTime.UtcNow;

            foreach (SoakProjectStart start in starts)
            {
                next += every;
                await Task.Delay(next - DateTime.UtcNow is { Ticks: > 0 } wait ? wait : TimeSpan.Zero);

                if (!await start.PressAsync(TimeSpan.FromMinutes(3)))
                {
                    TestContext.Out.WriteLine("A project start did not open every card within 3 minutes.");
                }
            }
        }
        catch (InvalidOperationException refused)
        {
            latencies.Add("project start failed", 0);
            TestContext.Out.WriteLine(refused.Message);
        }
        finally
        {
            foreach (SoakProjectStart start in starts)
            {
                start.Dispose();
            }
        }
    }

    public void Dispose()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    private static string Rows(IReadOnlyList<string> keys) =>
        "## Phase 0: Start\n\n### Objective 0.1: Soak\n- [ ] A criterion.\n\n**Pipeline:** feature\n"
        + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n"
        + string.Concat(keys.Select(key => $"| {key} | {key} | owner/{key} | a-repo |\n"));

    private static async Task<bool> Until(Func<bool> done, TimeSpan patience)
    {
        long began = Stopwatch.GetTimestamp();

        while (!done())
        {
            if (Stopwatch.GetElapsedTime(began) > patience)
            {
                return false;
            }

            await Task.Delay(50);
        }

        return true;
    }

    private int Opened()
    {
        lock (_fixture.Processes.Started)
        {
            return _fixture.Processes.Started.Count;
        }
    }

    private async Task<ProjectCardViewModel> StartableAsync()
    {
        ProjectCardViewModel? found = null;
        await _window.InvokeAsync(() => _fixture.Shell.Reconcile.Run());
        bool ready = await Until(() =>
        {
            found = _window.Invoke(() => _fixture.Shell.Board.ProjectCards.FirstOrDefault(each =>
                string.Equals(each.Name, Project, StringComparison.OrdinalIgnoreCase)
                && each.StartPlan is { CanStart: true, Keys.Count: > 1 } && each.StartCommand?.CanExecute(null) == true));

            return found is not null;
        }, Ready);

        return ready ? found! : throw new InvalidOperationException(
            $"{Project} never offered to start its {_keys.Count} cards: {_window.Invoke(Describe)}");
    }

    private string Describe()
    {
        ProjectFileReading? reading = _fixture.Shell.ProjectReadingOf(Project);
        string reads = reading is null ? "not read" : reading.IsReadable ? "reads" : reading.Describe;
        ProjectCardViewModel? card = _fixture.Shell.Board.ProjectCards.FirstOrDefault(each =>
            string.Equals(each.Name, Project, StringComparison.OrdinalIgnoreCase));

        return card is null
            ? $"no card for it; {reads}; {_fixture.Shell.Notice}"
            : $"{card.StartPlan?.ToolTip ?? "no start plan"}; start {(card.StartCommand?.CanExecute(null) == true ? "enabled" : "disabled")}; {reads}";
    }
}
