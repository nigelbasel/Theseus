using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Infrastructure.Persistence.Locks;
using Theseus.Infrastructure.Platform.Windows;
using Theseus.Model.Abstractions;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Locks;
using Theseus.Model.Persistence;
using Theseus.Model.Sessions;
using Theseus.Model.Settings;
using Theseus.Model.Setup;
using Theseus.Model.Stopping;
using Theseus.Model.Terminal;

namespace Theseus.App.Composition;

/// <summary>Locks: the machine's shared locks, their history, the sweep that frees a dead holder's, and the lock strip.</summary>
public sealed class LocksModule(StartupState startup)
{
    /// <summary>Registers the locks' objects.</summary>
    public void Register(IServiceCollection services)
    {
        services.AddSingleton<DockerTestContainers>();
        services.AddSingleton(provider => new LockHistory(startup.Files.Claim("locks-history.jsonl")));
        services.AddSingleton(provider => new TestRunBook(startup.Files.Claim("test-runs.jsonl")));
        services.AddSingleton(provider =>
        {
            BoardSnapshotSource snapshots = provider.GetRequiredService<BoardSnapshotSource>();

            return new TestRunRecorder(provider.GetRequiredService<TestRunBook>(), new TestResultFiles(), () => DateTimeOffset.UtcNow,
                card => snapshots.Current.Card(card)?.Workstream.Role is WorkstreamRole.Tester or WorkstreamRole.Verifier);
        });
        services.AddSingleton(provider =>
        {
            SystemClock clock = provider.GetRequiredService<SystemClock>();
            StoreHealth storeHealth = provider.GetRequiredService<StoreHealth>();
            BoardSnapshotSource snapshots = provider.GetRequiredService<BoardSnapshotSource>();
            LinkBook links = provider.GetRequiredService<LinkBook>();

            return new LockBook(
                new LockStateStore(startup.Files.Claim("locks.json"), storeHealth),
                provider.GetRequiredService<LockHistory>(),
                new RegistryLockLiveness(new ProcessProbe(), new SessionRegistryReader(SessionRegistryReader.DefaultDirectory, new ProcessProbe()), clock),
                clock,
                new WindowsProcessTree(new ProcessProbe()),
                OrphanCleaner.ForThisMachine(new ProcessProbe(), provider.GetRequiredService<DockerTestContainers>()),
                cardFamily: card => RunFamily.Of(card, snapshots.Current, links.Active),
                tableStore: new ResourceTableStore(startup.Files.Claim("resources.json"), storeHealth),
                memory: new WindowsMachineMemory(),
                memoryRule: new MemoryRuleStore(startup.Files.Claim("lock-memory.json"), storeHealth).Load);
        });
        services.AddSingleton(provider =>
        {
            ShellViewModel shell = provider.GetRequiredService<ShellViewModel>();

            return new LocksViewModel(provider.GetRequiredService<LockBook>(), () => DateTimeOffset.UtcNow,
                ticket => LockColours.For(ticket, shell.Board.Cards), provider.GetRequiredService<DockerTestContainers>(),
                (ticket, now) => LockIdle.For(ticket, shell.Board.Cards, now)) { Settings = provider.GetRequiredService<SettingsStore>() };
        });
    }

    public void ReadStores(IServiceProvider services)
    {
        services.GetRequiredService<LockHistory>();
        services.GetRequiredService<TestRunBook>();
        services.GetRequiredService<LockBook>();
    }

    /// <summary>Starts the sweep, and gives the shell the lock strip, which shares the right-hand side with the chains.</summary>
    public void Wire(IServiceProvider services)
    {
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();
        ChainsViewModel chains = services.GetRequiredService<ChainsViewModel>();
        LockBook locks = services.GetRequiredService<LockBook>();
        BoardSnapshotSource snapshots = services.GetRequiredService<BoardSnapshotSource>();
        LockGrantTells tells = new LockGrantTells(new NextTurnTells(new StopRequestStore(startup.Folders.Tells)),
            new SessionRegistryReader(SessionRegistryReader.DefaultDirectory, new ProcessProbe()),
            key => snapshots.Current.Card(key)?.Title ?? key,
            () => new StopHookRegistration(startup.Folders.ClaudeConfig, Path.Combine(startup.Folders.Install, "Theseus.Hook.exe")).IsRegistered,
            ConsoleTyping.TypeLine);
        locks.ToldGranted += (_, notice) => shell.BusyLine.Work.Run("Telling a session its lock is granted…", () => locks.Told(notice, tells.Tell(notice)));

        TestRunBook runs = services.GetRequiredService<TestRunBook>();
        _ = shell.BusyLine.Work.Run("Reading the test runs…", runs.Load);

        startup.LockSweep = shell.BusyLine.Work.Every("Looking for locks nobody holds…", TimeSpan.Zero, TimeSpan.FromSeconds(15), locks.Sweep);
        LocksViewModel strip = services.GetRequiredService<LocksViewModel>();
        startup.Locks = strip;
        strip.Work = shell.BusyLine.Work;
        shell.Locks = strip;
        shell.LockBook = locks;

        // Locks and Chains share the right-hand side and never sit side by side: with the sessions
        // panel open as well, two would leave the board one column wide.
        strip.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(LocksViewModel.IsOpen) && strip.IsOpen)
            {
                chains.IsOpen = false;
            }
        };
        chains.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ChainsViewModel.IsOpen) && chains.IsOpen)
            {
                strip.IsOpen = false;
            }
        };
    }
}
