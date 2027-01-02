using Microsoft.Extensions.DependencyInjection;
using Theseus.App.ViewModels;

namespace Theseus.App.Composition;

/// <summary>
/// The composition root: each feature's module says how its objects are built, and <see cref="Start"/> wires them in
/// a fixed order: a store opens only after a restore, the board is built only after the migration that may rewrite the
/// settings it reads, and what works on the cards starts only after they are read.
/// </summary>
public sealed class TheseusComposition
{
    private readonly StartupState _startup;
    private readonly FrameModule _frame;
    private readonly BoardModule _board;
    private readonly SessionsModule _sessions;
    private readonly LinksModule _links;
    private readonly WorkstreamsModule _workstreams;
    private readonly ProposalsModule _proposals;
    private readonly GuardsModule _guards;
    private readonly SettingsModule _settings;
    private readonly MachineModule _machine;
    private readonly LocksModule _locks;
    private readonly ProjectsModule _projects;
    private readonly DutiesModule _duties;
    private readonly TimeModule _time;
    private readonly MethodModule _method;
    private readonly ServerModule _server;
    private readonly RunsModule _runs;
    private readonly UpdatesModule _updates;

    /// <summary>Creates the modules of one start.</summary>
    public TheseusComposition(StartupState startup)
    {
        _startup = startup;
        _frame = new FrameModule(startup);
        _board = new BoardModule(startup);
        _sessions = new SessionsModule(startup);
        _links = new LinksModule(startup);
        _workstreams = new WorkstreamsModule(startup);
        _proposals = new ProposalsModule(startup);
        _guards = new GuardsModule(startup);
        _settings = new SettingsModule(startup);
        _machine = new MachineModule(startup);
        _locks = new LocksModule(startup);
        _projects = new ProjectsModule(startup);
        _duties = new DutiesModule(startup);
        _time = new TimeModule(startup, _projects);
        _method = new MethodModule(startup);
        _server = new ServerModule(startup, _time);
        _runs = new RunsModule(startup);
        _updates = new UpdatesModule(startup);
    }

    /// <summary>Every object a start builds, as each feature's module registers it.</summary>
    public IServiceCollection Services()
    {
        ServiceCollection services = new();
        services.AddSingleton(_startup);
        _frame.Register(services);
        _board.Register(services);
        _sessions.Register(services);
        _links.Register(services);
        _workstreams.Register(services);
        _proposals.Register(services);
        _machine.Register(services);
        _locks.Register(services);
        _projects.Register(services);
        _duties.Register(services);
        _time.Register(services);
        _method.Register(services);
        _server.Register(services);

        return services;
    }

    /// <summary>Builds what the main window needs and shows it, then reads the cards and wires what works on them.</summary>
    public void Start()
    {
        _frame.RestoreAndSnapshot();
        _startup.Doing(StartupState.PreparingLauncher);
        _sessions.PrepareLauncher();

        // Not disposed: what it built runs until exit, and StartupState.Stop stops it in its own order.
        _startup.Doing(StartupState.ReadingSettings);
        ServiceProvider services = Services().BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        _board.Migrate(services);
        _startup.Doing(StartupState.BuildingBoard);
        _frame.BuildShell(services);
        _links.Wire(services);
        _workstreams.Wire(services);
        _proposals.Wire(services);
        _sessions.WireLaunches(services);
        _method.WirePlugin(services);
        _sessions.WarnOfChildSession(services);
        _guards.WireConfirms(services);
        _settings.WireAutoMode(services);
        _frame.WireFirstRun(services);
        _settings.WireFolderTrust(services);
        _guards.SayNotice(services);
        _startup.Steps.Mark("services wired", StartupState.StartUp);
        _startup.Doing(StartupState.OpeningBoard);
        _frame.ShowWindow(services);
        Finish(services);
    }

    // The sweep of the locks, the sampler and the tool server act on the board's cards, so none starts until they are read.
    private async void Finish(IServiceProvider services)
    {
        const string reading = "Reading your cards and projects…";
        const string sessions = "Finding the sessions that are running…";
        const string server = "Starting the server sessions talk to…";
        const string finishing = "Finishing starting…";

        using BusyScope busy = _frame.Busy(services, reading);
        _startup.Doing(reading);
        await _frame.FirstDraw(services);
        await busy.Run(() =>
        {
            ReadStores(services);

            return true;
        });

        await new WiringSteps(Say).Run(
            (sessions, () => _machine.Wire(services)),
            (sessions, () => _locks.Wire(services)),
            (sessions, () => _projects.Wire(services)),
            (sessions, () => _time.WireStandup(services)),
            (server, () => _server.WireHandler(services)),
            (server, () => _runs.Wire(services)),
            (server, () => _time.WireRecording(services)),
            (server, () => _time.WireTimeWindow(services)),
            (server, () => _server.Serve(services)),

            // A refresh between steps starts a due duty's card, which needs the runner and the server's address.
            (sessions, () => _duties.Wire(services)),
            (sessions, () => _sessions.WatchRegistry(services)),
            (finishing, () => _sessions.ShowJumpList(services)),
            (finishing, () => _updates.Wire(services)),
            (finishing, () => _workstreams.WireCiStatus(services)),
            (finishing, () => _method.Wire(services)),
            (finishing, () => _frame.ShowWhatWasWired(services)));

        _startup.Steps.Mark("services started", StartupState.StartUp);
        _frame.Ready(services);

        void Say(string doing)
        {
            _startup.Doing(doing);
            busy.Say(doing);
        }
    }

    private void ReadStores(IServiceProvider services)
    {
        _links.ReadStores(services);
        _locks.ReadStores(services);
        _projects.ReadStores(services);
        _duties.ReadStores(services);
        _time.ReadStores(services);
    }
}
