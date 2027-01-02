using System.Windows.Input;
using Theseus.App.ViewModels;
using Theseus.Model.Persistence;

namespace Theseus.Tests.Performance;

/// <summary>
/// The window never freezes: pressing a command holds the window's thread for no more than the budget, over a board shaped as
/// one is after weeks of projects, and makes no watched read and no save on it. A file is saved there by any store, one added
/// later included, when <see cref="Theseus.Model.Persistence.SaveMoves"/> says so. The plans, the project files, the run log, the stop
/// requests, the messages for sessions, the workflow files and the looks at the terminal windows are watched. The board file, the
/// stores <see cref="ShellStores"/> gives as classes, and code that opens a file itself are held by the timing alone. The
/// settings, the session registry, the session titles and the to-do lists are kept in memory here, so what they cost on a real
/// disk is not measured. Every command is in CommandBudget.txt with the state it is pressed in, so a new one is pressed too.
/// </summary>
[TestFixture]
[NonParallelizable]
[Apartment(ApartmentState.STA)]
public class CommandBudgetTests
{
    private const int Presses = 3;
    private static readonly TimeSpan StoreReadTakes = TimeSpan.FromMilliseconds(150);

    private WindowThreadAllowance _allowance = null!;
    private PressedBoard _full = null!;
    private PressedBoard _small = null!;

    // In the order of their states, so that a state is reached again only when a press used it up.
    public static IEnumerable<string> Pressed() =>
        new CommandBudgetList().Entries.Where(entry => CommandStates.All.ContainsKey(entry.Value))
            .OrderBy(entry => entry.Value, StringComparer.Ordinal).Select(entry => entry.Key);

    [OneTimeSetUp]
    public void Build()
    {
        _full = new PressedBoard(SyntheticDataFolder.CreateWithCardsAside);
        _small = new PressedBoard(SyntheticDataFolder.CreateSmallWithCardsAside);
        _allowance = new WindowThreadAllowance();
    }

    [Test]
    [Order(1)]
    public void AReadOnTheWindowsThread_IsNoted()
    {
        _ = _small.Ready("ShellViewModel.RefreshCommand");
        WatchedReads reads = _small.Shell.Fixture.Reads;
        reads.Takes = TimeSpan.FromTicks(1);
        _small.Shell.Window.Run(() => _small.Shell.Fixture.Stores.StopRequests.Pending());
        reads.Takes = TimeSpan.Zero;

        Assert.That(reads.OnTheWindow, Is.EqualTo(new[] { "IStopRequestStore.Pending, asked for by the test" }));
    }

    [Test]
    [Order(2)]
    public void ASaveOnTheWindowsThread_IsNoted_AndOneOffItIsNot()
    {
        _ = _small.Ready("ShellViewModel.RefreshCommand");
        WatchedReads reads = _small.Shell.Fixture.Reads;
        string file = Path.Combine(_small.Shell.Fixture.Folders.Data, "a-new-store.json");

        using (reads.NoteSaves())
        {
            AtomicFile.WriteAllText(file, "[]");
            new JsonLinesLog<int>(file + "l").Append(1);
            Task.Run(() => AtomicFile.WriteAllText(file, "[1]")).Wait();
        }

        AtomicFile.WriteAllText(file, "[2]");

        Assert.That(reads.SavedOnTheWindow, Is.EqualTo(new[] { "a-new-store.json, asked for by the test", "a-new-store.jsonl, asked for by the test" }));
    }

    [OneTimeTearDown]
    public void Finish()
    {
        _full.Dispose();
        _small.Dispose();
    }

    [Test]
    public void EveryCommand_IsInTheList()
    {
        IEnumerable<string> listed = new CommandBudgetList().Entries.Keys;
        string[] offered = [.. Offered()];

        Assert.That(string.Join('\n', offered.Except(listed).Order(StringComparer.Ordinal)), Is.Empty, "commands CommandBudget.txt does not list");
        Assert.That(string.Join('\n', listed.Except(offered)), Is.Empty, "commands CommandBudget.txt lists that are gone");
    }

    [Test]
    public void EveryCommandInTheList_IsMeasuredInAKnownWay()
    {
        Assert.That(new CommandBudgetList().Entries.Where(entry =>
            !entry.Value.StartsWith(CommandBudgetList.PassesTo, StringComparison.Ordinal)
            && !CommandStates.All.ContainsKey(CommandBudgetList.StateOf(entry.Value))), Is.Empty);
    }

    [Test]
    public void ACommandThatOnlyPassesThePressOn_PassesItToOneWithAStateOfItsOwn()
    {
        CommandBudgetList list = new();

        Assert.That(list.PassedOn.Where(entry => !CommandStates.All.ContainsKey(CommandBudgetList.StateOf(list.Entries.GetValueOrDefault(entry.Value, string.Empty)))), Is.Empty);
    }

    [TestCaseSource(nameof(Pressed))]
    public void ACommand_GivesTheWindowBack_WithinTheBudget_AndReadsNoStoreOnIt(string name)
    {
        string timed = Timed(name, out bool isWithinBudget);
        IReadOnlyCollection<string> read = ReadOnTheWindow(name, out string failure);
        string[] saved = [.. _small.Shell.Fixture.Reads.SavedOnTheWindow.Distinct()];

        Assert.Multiple(() =>
        {
            Assert.That(isWithinBudget, Is.True, timed);
            Assert.That(read, Is.Empty, $"{name} read these on the window's thread");
            Assert.That(saved, Is.Empty, $"{name} saved these on the window's thread");
            Assert.That(failure, Is.Empty, $"{name} failed, so its press shows nothing");
        });
    }

    private string Timed(string name, out bool isWithinBudget)
    {
        List<HeldPress> presses = [];

        // One press within the budget is enough: a slower one shared the machine with something else.
        while (presses.Count < Presses && !presses.Any(press => press.IsWithinBudget))
        {
            // Each further press has a board to itself, so that none is quick only because an earlier one did its work, nor slow
            // for what one left running.
            if (presses.Count > 0)
            {
                _full.MakeAgain();
            }

            (ICommand command, object? parameter) = _full.Ready(name);

            presses.Add(_allowance.Time(() => _full.Shell.Window.Run(() => command.Execute(parameter))));
            _full.Shell.Window.Settle(TimeSpan.FromMilliseconds(100));
        }

        string said = $"{name}: {string.Join("; ", presses)}";
        TestContext.Out.WriteLine(said);
        isWithinBudget = presses.Any(press => press.IsWithinBudget);

        return said;
    }

    // Over a small board: where a read is made does not depend on how much there is to read.
    private IReadOnlyCollection<string> ReadOnTheWindow(string name, out string failure)
    {
        (ICommand command, object? parameter) = _small.Ready(name);
        StagedShell shell = _small.Shell;
        WatchedReads reads = shell.Fixture.Reads;
        shell.Settle();

        // A run has just ended elsewhere, so the run log has to be gone through again.
        shell.Fixture.RanAndCrashed("a-card-long-gone", shell.Fixture.Clock.UtcNow.AddDays(-9));
        reads.OnTheWindow.Clear();
        shell.Shell.Say(string.Empty);
        reads.Takes = StoreReadTakes;
        using IDisposable noting = reads.NoteSaves();

        try
        {
            shell.Window.Run(() => command.Execute(parameter));
            shell.HeldOpen = null;
            shell.Window.Settle(StoreReadTakes * 2);

            // Noted still, but no longer slowed: only a press can wait for a read, and a refresh makes hundreds.
            reads.Takes = TimeSpan.FromTicks(1);
            shell.SettleAfterPress();
        }
        finally
        {
            reads.Takes = TimeSpan.Zero;
        }

        failure = shell.Shell.NoticeSeverity == NoticeSeverity.Error ? shell.Shell.Notice : string.Empty;

        return [.. reads.OnTheWindow];
    }

    private static IEnumerable<string> Offered() =>
        new[] { typeof(ShellViewModel).Assembly, typeof(Theseus.ViewModels.Primitives.Command).Assembly }
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsClass && type.IsPublic)
            .SelectMany(type => type.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.DeclaredOnly)
                .Where(property => typeof(ICommand).IsAssignableFrom(property.PropertyType))
                .Select(property => $"{type.Name}.{property.Name}"));
}
