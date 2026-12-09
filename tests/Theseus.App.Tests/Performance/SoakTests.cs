using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Infrastructure.Persistence.Projects;
using Theseus.Model.Abstractions;
using Theseus.Model.Attention;
using Theseus.Model.Board;
using Theseus.Model.Diagnostics;
using Theseus.Model.Locks;
using Theseus.Model.Mcp;
using Theseus.Model.Persistence;
using Theseus.Model.Projects;
using Theseus.Model.Settings;

namespace Theseus.Tests.Performance;

/// <summary>
/// The factory's full load, reproduced against a Theseus server on its own data folder and port: forty sessions calling
/// tools, some of which wait on the board's thread; a lock queue of twenty taking turns; a board refreshing every few
/// seconds; headless runs whose children never read their stdin or are slow to start; and, when THESEUS_SOAK_LOAD is <c>reference</c>, every processor busy, memory taken down to a floor and the
/// disk kept writing. It reports each budget: window holds over 100 ms, tool calls over 2 s, lock calls and grants over
/// 5 s; and it fails when the board is held for 5 s or more, or is still held when the soak ends. THESEUS_SOAK_REPORT names a file for the table. THESEUS_SOAK_PATIENCE_MS=-1 makes tools wait on the board for as
/// long as it takes, as they did before tools had a patience, for a before-and-after.
/// </summary>
[TestFixture]
[Explicit("A soak run: minutes long, and it loads the machine when asked to")]
[NonParallelizable]
public class SoakTests
{
    private static readonly TimeSpan ToolBudget = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan LockBudget = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan WindowBudget = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan StuckBoard = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan WarmUp = TimeSpan.FromSeconds(15);

    private readonly SoakLatencies _latencies = new();
    private long _lastRelease = Stopwatch.GetTimestamp();

    [Test]
    public async Task TheFactorysLoad_IsHeldWithinTheToolAndLockBudgets()
    {
        SoakProfile profile = SoakProfile.FromEnvironment();
        using SyntheticDataFolder data = SyntheticDataFolder.Create();
        DataFolderPaths paths = data.Paths;
        IReadOnlyList<string> keys = data.Keys;
        Reconciliation? reconcile = null;
        using SoakBoard window = new(() => reconcile?.RunInBackground() ?? Task.CompletedTask, profile.RefreshEvery, _latencies);
        window.Dispatcher.Invoke(() =>
        {
            BoardViewModel board = new(new PlanStore(paths.Plans), new BoardStore(paths.Board), new SettingsStore(paths.Settings));
            reconcile = new Reconciliation([new ReadingStep("board", "Board", board.Reading)],
                () => new StepTimer(TimeProvider.System, new StepLog((_, _) => { }, (_, _) => { })), read => Task.Run(read));
        });
        ProjectFileRepository repository = new();
        Dictionary<string, ProjectFileReading> readings = Readings(repository, paths.Projects);
        LockBook book = new(new LockStateStore(Path.Combine(paths.Locks, "soak-locks.json")),
            new LockHistory(Path.Combine(paths.Locks, "soak-locks-history.jsonl")), new SoakLiveness(), new SystemClock());
        RunLog runs = new(paths.Runs);
        BoardPatience patience = new(profile.Patience ?? BoardPatience.Default);
        McpHandler handler = new(new WorkLog(paths.Work), () => [],
            sessionId => new McpSession(sessionId,
                runs.Read().LastOrDefault(run => run.ClaudeSessionId == sessionId)?.WorkstreamKey ?? keys[Index(sessionId) % SyntheticDataFolder.LiveCards],
                sessionId),
            () => DateTimeOffset.UtcNow, locks: book,
            projectTools: new ProjectTools(key => new ProjectMember($"project-{IndexOf(keys, key) / 25}", key),
                name => readings.GetValueOrDefault(name), new StageReportBook(Path.Combine(paths.Root, "soak-stage-skips.json")),
                () => DateTimeOffset.UtcNow, null,
                (project, edit) => window.Dispatcher.InvokeAsync(() =>
                {
                    string written = repository.Apply(readings[project], edit);
                    readings = Readings(repository, paths.Projects);

                    return written;
                }).Task)
            {
                Patience = patience,
            })
        {
            Patience = patience,
        };
        int port = FreePort();
        await using McpHttpServer server = new(handler, port, new LocalRequestGate(), new LockHttpApi(book, () => DateTimeOffset.UtcNow));
        Assert.That(server.Start(), Is.True, "the soak server could not listen");

        using HttpClient client = new() { Timeout = TimeSpan.FromMinutes(5) };
        DateTime until = DateTime.UtcNow + WarmUp + profile.Duration;
        using LoadGenerator? load = profile.MachineLoad ? new LoadGenerator(profile.MemoryFloorBytes) : null;
        using SoakHeadless headless = new(window.Dispatcher, paths.Root, _latencies, profile.SlowStart);
        using SoakStallWatch stalls = new(_latencies);
        List<Task> work = [.. Enumerable.Range(0, profile.Sessions).Select(session => Session(client, port, session, profile, until))];
        work.AddRange(Enumerable.Range(0, profile.LockPollers).Select(poller => Poller(client, port, poller, profile, until)));
        work.Add(Headless(headless, profile, until));
        await Task.Delay(WarmUp);
        IReadOnlyList<(string Name, double Milliseconds)> warming = _latencies.Restart();
        TimeSpan pausedBefore = GC.GetTotalPauseDuration();
        int fullBefore = GC.CollectionCount(2);

        await Task.WhenAll(work);
        TimeSpan stillHeld = window.Silent;
        _latencies.Add("window still held at the end", stillHeld.TotalMilliseconds);

        string report = Report(profile, load?.HeldBytes ?? 0)
            + string.Create(CultureInfo.InvariantCulture,
                $"{Environment.NewLine}Garbage collection: {(GC.GetTotalPauseDuration() - pausedBefore).TotalMilliseconds:0} ms paused in all, "
                + $"{GC.CollectionCount(2) - fullBefore} full collections.{Environment.NewLine}")
            + Outliers()
            + $"{Environment.NewLine}Not counted: the first {WarmUp.TotalSeconds:0} s, as a cold process starts every session at once. Its slowest: "
            + string.Join(", ", warming.Select(each => string.Create(CultureInfo.InvariantCulture, $"{each.Name} {each.Milliseconds:0} ms")))
            + $".{Environment.NewLine}";
        TestContext.Out.WriteLine(report);

        if (Environment.GetEnvironmentVariable("THESEUS_SOAK_REPORT") is { Length: > 0 } output)
        {
            File.WriteAllText(output, report);
        }

        Assert.Multiple(() =>
        {
            Assert.That(_latencies.Of("tool ").Count(each => each > ToolBudget.TotalMilliseconds), Is.Zero, "tool calls over 2 s");
            Assert.That(_latencies.Of("lock ").Count(each => each > LockBudget.TotalMilliseconds), Is.Zero, "lock calls over 5 s");
            Assert.That(_latencies.Of("grant").Count(each => each > LockBudget.TotalMilliseconds), Is.Zero, "lock grants over 5 s");
            Assert.That(_latencies.Of("window hold").Count(each => each >= StuckBoard.TotalMilliseconds), Is.Zero, "window holds of 5 s or more");
            Assert.That(stillHeld, Is.LessThan(StuckBoard), "the board was still held when the soak ended");

            if (profile.HoldsWithinBudget)
            {
                Assert.That(_latencies.Of("window hold").Count(each => each > WindowBudget.TotalMilliseconds), Is.Zero, "window holds over 100 ms");
            }
        });
    }

    private async Task Session(HttpClient client, int port, int session, SoakProfile profile, DateTime until)
    {
        string url = $"http://localhost:{port}/mcp/soak-session-{session}";
        int call = session;
        await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next((int)profile.CallEvery.TotalMilliseconds)));

        while (DateTime.UtcNow < until)
        {
            (string tool, JsonObject arguments) = (call++ % 10) switch
            {
                0 => ("record_decision", new JsonObject { ["decision"] = $"Soak decision {call}", ["by"] = "Soak" }),
                3 or 7 => ("locks", new JsonObject()),
                _ => ("whoami", new JsonObject()),
            };
            await Timed(client, url, $"tool {tool}", ToolCall(tool, arguments, call));
            await Task.Delay(profile.CallEvery);
        }
    }

    private static async Task Headless(SoakHeadless headless, SoakProfile profile, DateTime until)
    {
        int run = 0;

        while (DateTime.UtcNow < until)
        {
            Task submitted = headless.SubmitAsync(run++);
            await Task.WhenAny(submitted, Task.Delay(profile.HeadlessEvery));
            await Task.Delay(profile.HeadlessEvery);
        }
    }

    private async Task Poller(HttpClient client, int port, int poller, SoakProfile profile, DateTime until)
    {
        string url = $"http://localhost:{port}/locks/";

        while (DateTime.UtcNow < until)
        {
            JsonNode asked = await Timed(client, url + "request", "lock request",
                $$"""{"lock":"tests","who":"soak-poller-{{poller}}","purpose":"soak","mode":"process"}""");
            string token = asked["token"]?.GetValue<string>() ?? string.Empty;
            string status = asked["status"]?.GetValue<string>() ?? string.Empty;

            while (status == "waiting" && DateTime.UtcNow < until)
            {
                await Task.Delay(profile.PollEvery);
                status = (await Timed(client, url + "check", "lock check", $$"""{"token":"{{token}}"}"""))["status"]?.GetValue<string>() ?? string.Empty;
            }

            if (status != "granted")
            {
                continue;
            }

            _latencies.Add("grant after release", Stopwatch.GetElapsedTime(Interlocked.Read(ref _lastRelease)).TotalMilliseconds);
            await Timed(client, url + "attach", "lock attach", $$"""{"token":"{{token}}","pid":{{Environment.ProcessId}}}""");
            await Task.Delay(profile.HolderFor);
            await Timed(client, url + "finish", "lock finish", $$"""{"token":"{{token}}","exit":0}""");
            Interlocked.Exchange(ref _lastRelease, Stopwatch.GetTimestamp());
        }
    }

    private async Task<JsonNode> Timed(HttpClient client, string url, string name, string body)
    {
        long started = Stopwatch.GetTimestamp();

        try
        {
            using HttpResponseMessage response = await client.PostAsync(url, new StringContent(body, Encoding.UTF8, "application/json"));
            string text = await response.Content.ReadAsStringAsync();

            return JsonNode.Parse(text) ?? new JsonObject();
        }
        catch (Exception failure) when (failure is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            _latencies.Add($"{name} failed", Stopwatch.GetElapsedTime(started).TotalMilliseconds);

            return new JsonObject();
        }
        finally
        {
            _latencies.Add(name, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }

    private string Report(SoakProfile profile, long heldBytes)
    {
        StringBuilder table = new();
        table.AppendLine(CultureInfo.InvariantCulture,
                $"Soak: {profile.Duration.TotalMinutes:0} min, {profile.Sessions} sessions every {profile.CallEvery.TotalSeconds:0} s, "
                + $"{profile.LockPollers} lock pollers, board refresh every {profile.RefreshEvery.TotalSeconds:0} s, "
                + $"machine load {(profile.MachineLoad ? $"{LoadGenerator.Targets}, free memory to the floor ({heldBytes / (1024 * 1024 * 1024)} GB held at the end)" : "off")}, "
                + $"window budget {(profile.HoldsWithinBudget ? "enforced" : "reported only")}, "
                + $"tool patience {(profile.Patience == Timeout.InfiniteTimeSpan ? "none (before)" : $"{(profile.Patience ?? BoardPatience.Default).TotalMilliseconds:0} ms")}")
            .AppendLine()
            .AppendLine("| Measure | Count | p50 ms | p95 ms | max ms | Over budget |")
            .AppendLine("|---|---|---|---|---|---|");

        foreach ((string name, IReadOnlyList<double> milliseconds) in _latencies.All())
        {
            double budget = name.StartsWith("tool", StringComparison.Ordinal) ? ToolBudget.TotalMilliseconds
                : name.StartsWith("lock", StringComparison.Ordinal) || name.StartsWith("grant", StringComparison.Ordinal) ? LockBudget.TotalMilliseconds
                : name == "window hold" ? WindowBudget.TotalMilliseconds
                : double.MaxValue;
            List<double> sorted = [.. milliseconds.Order()];
            table.AppendLine(CultureInfo.InvariantCulture,
                $"| {name} | {sorted.Count} | {At(sorted, 0.5):0} | {At(sorted, 0.95):0} | {sorted[^1]:0} | "
                + $"{(budget == double.MaxValue ? "" : sorted.Count(each => each > budget).ToString(CultureInfo.InvariantCulture))} |");
        }

        return table.ToString();
    }

    private string Outliers()
    {
        StringBuilder table = new StringBuilder()
            .AppendLine()
            .AppendLine("The slowest, with the time each ended:")
            .AppendLine()
            .AppendLine("| Ended | Measure | ms |")
            .AppendLine("|---|---|---|");

        foreach ((DateTime at, string name, double milliseconds) in _latencies.Outliers().Take(25))
        {
            table.AppendLine(CultureInfo.InvariantCulture, $"| {at:HH:mm:ss.fff} | {name} | {milliseconds:0} |");
        }

        return table.ToString();
    }

    private static double At(List<double> sorted, double share) => sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * share))];

    private static string ToolCall(string tool, JsonObject arguments, int id) => new JsonObject
    {
        ["jsonrpc"] = "2.0",
        ["id"] = id,
        ["method"] = "tools/call",
        ["params"] = new JsonObject { ["name"] = tool, ["arguments"] = arguments },
    }.ToJsonString();

    private static Dictionary<string, ProjectFileReading> Readings(ProjectFileRepository repository, string folder) =>
        repository.ReadAll(folder).ToDictionary(reading => reading.Name, StringComparer.OrdinalIgnoreCase);

    private static int Index(string sessionId) =>
        int.TryParse(sessionId[(sessionId.LastIndexOf('-') + 1)..], CultureInfo.InvariantCulture, out int index) ? index : 0;

    private static int IndexOf(IReadOnlyList<string> keys, string key)
    {
        for (int index = 0; index < keys.Count; index++)
        {
            if (string.Equals(keys[index], key, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return 0;
    }

    private static int FreePort()
    {
        TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        return port;
    }
}
