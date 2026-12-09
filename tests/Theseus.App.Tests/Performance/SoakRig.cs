using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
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
/// A Theseus to soak, on its own data folder and port, wired as the app wires itself: a board refreshed off the
/// window's thread, a lock book, the tool server, and project files written on the tool's own thread.
/// </summary>
internal sealed class SoakRig : IAsyncDisposable
{
    private readonly SyntheticDataFolder _data;
    private readonly McpHttpServer _server;

    private SoakRig(SyntheticDataFolder data, SoakBoard window, McpHttpServer server, int port)
    {
        _data = data;
        Window = window;
        _server = server;
        Port = port;
    }

    /// <summary>The window's thread.</summary>
    public SoakBoard Window { get; }

    /// <summary>The port the tool server listens on.</summary>
    public int Port { get; }

    /// <summary>The data folder's root.</summary>
    public string Root => _data.Paths.Root;

    /// <summary>Builds and starts it.</summary>
    public static SoakRig Start(SoakProfile profile, SoakLatencies latencies)
    {
        SyntheticDataFolder data = SyntheticDataFolder.Create();
        DataFolderPaths paths = data.Paths;
        Reconciliation? reconcile = null;
        SoakBoard window = new(() => reconcile?.RunInBackground() ?? Task.CompletedTask, profile.RefreshEvery, latencies);
        window.Dispatcher.Invoke(() =>
        {
            BoardViewModel board = new(new PlanStore(paths.Plans), new BoardStore(paths.Board), new SettingsStore(paths.Settings));
            reconcile = new Reconciliation([new ReadingStep("board", "Board", board.Reading)],
                () => new StepTimer(TimeProvider.System, new StepLog((_, _) => { }, (_, _) => { })), read => Task.Run(read))
            {
                ShowReading = window.Reading,
            };
        });
        LockBook book = new(new LockStateStore(Path.Combine(paths.Locks, "soak-locks.json")),
            new LockHistory(Path.Combine(paths.Locks, "soak-locks-history.jsonl")), new SoakLiveness(), new SystemClock());
        int port = FreePort();
        McpHttpServer server = new(Handler(data, window, book, profile), port, new LocalRequestGate(), new LockHttpApi(book, () => DateTimeOffset.UtcNow));

        if (!server.Start())
        {
            throw new InvalidOperationException("The soak server could not listen.");
        }

        return new SoakRig(data, window, server, port);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _server.DisposeAsync();
        Window.Dispose();
        _data.Dispose();
    }

    private static McpHandler Handler(SyntheticDataFolder data, SoakBoard window, LockBook book, SoakProfile profile)
    {
        DataFolderPaths paths = data.Paths;
        IReadOnlyList<string> keys = data.Keys;
        ProjectFileRepository repository = new();
        ConcurrentDictionary<string, ProjectFileReading> readings = new(
            repository.ReadAll(paths.Projects).ToDictionary(reading => reading.Name, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);
        ProjectFileWrites writes = new(repository);
        RunLog runs = new(paths.Runs);
        BoardPatience patience = new(profile.Patience ?? BoardPatience.Default);

        return new McpHandler(new WorkLog(paths.Work), () => [],
            sessionId => new McpSession(sessionId,
                runs.Read().LastOrDefault(run => run.ClaudeSessionId == sessionId)?.WorkstreamKey ?? keys[Index(sessionId) % SyntheticDataFolder.LiveCards],
                sessionId),
            () => DateTimeOffset.UtcNow, locks: book,
            projectTools: new ProjectTools(key => new ProjectMember($"project-{IndexOf(keys, key) / 25}", key),
                name => readings.GetValueOrDefault(name), new StageReportBook(Path.Combine(paths.Root, "soak-stage-skips.json")),
                () => DateTimeOffset.UtcNow, null,
                (project, edit) => Task.Run(() =>
                {
                    string written = writes.Write(readings[project], edit).Text!;
                    window.Dispatcher.BeginInvoke(() =>
                    {
                        if (writes.Latest(readings[project]) is { } latest)
                        {
                            readings[project] = latest;
                        }
                    });

                    return written;
                }))
            {
                Patience = patience,
            })
        {
            Patience = patience,
        };
    }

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
