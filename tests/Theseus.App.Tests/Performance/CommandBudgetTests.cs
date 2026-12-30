using System.Windows.Input;
using Theseus.App.ViewModels;

namespace Theseus.Tests.Performance;

/// <summary>
/// The window never freezes: pressing a command holds the window's thread for no more than the budget, and reads no store
/// on it, over a board shaped as one is after weeks of projects. Every command is in CommandBudget.txt with the state it is
/// pressed in, so a new one is pressed too.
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
        _full = new PressedBoard(SyntheticDataFolder.CreateWithCardsAside());
        _small = new PressedBoard(SyntheticDataFolder.CreateSmallWithCardsAside());
        _allowance = new WindowThreadAllowance();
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
            !entry.Value.EndsWith(CommandBudgetList.KnownSlow, StringComparison.Ordinal) && !entry.Value.StartsWith(CommandBudgetList.PassesTo, StringComparison.Ordinal)
            && !CommandStates.All.ContainsKey(entry.Value)), Is.Empty);
    }

    [Test]
    public void ACommandThatOnlyPassesThePressOn_PassesItToOneThatIsPressed()
    {
        Assert.That(new CommandBudgetList().PassedOn.Where(entry => !Pressed().Contains(entry.Value)), Is.Empty);
    }

    [TestCaseSource(nameof(Pressed))]
    public void ACommand_GivesTheWindowBack_WithinTheBudget_AndReadsNoStoreOnIt(string name)
    {
        string timed = Timed(name, out bool isWithinBudget);
        IReadOnlyCollection<string> read = ReadOnTheWindow(name);

        Assert.Multiple(() =>
        {
            Assert.That(isWithinBudget, Is.True, timed);
            Assert.That(read, Is.Empty, $"{name} read these on the window's thread");
        });
    }

    private string Timed(string name, out bool isWithinBudget)
    {
        List<HeldPress> presses = [];

        // One press within the budget is enough: a slower one shared the machine with something else.
        while (presses.Count < Presses && !presses.Any(press => press.IsWithinBudget))
        {
            // The last press has a board to itself, so that none fails for what an earlier one left running.
            if (presses.Count == Presses - 1)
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
    private IReadOnlyCollection<string> ReadOnTheWindow(string name)
    {
        (ICommand command, object? parameter) = _small.Ready(name);
        StagedShell shell = _small.Shell;
        WatchedReads reads = shell.Fixture.Reads;
        shell.Settle();
        reads.OnTheWindow.Clear();
        reads.Takes = StoreReadTakes;

        try
        {
            shell.Window.Run(() => command.Execute(parameter));
            shell.Window.Settle(StoreReadTakes * 2);

            // Noted still, but no longer slowed: only a press can wait for a read, and a refresh makes hundreds.
            reads.Takes = TimeSpan.FromTicks(1);
            shell.Settle();
        }
        finally
        {
            reads.Takes = TimeSpan.Zero;
        }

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
