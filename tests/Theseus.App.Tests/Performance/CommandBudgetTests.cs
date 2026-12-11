using System.Diagnostics;
using System.Windows.Input;
using Theseus.App.ViewModels;

namespace Theseus.Tests.Performance;

/// <summary>
/// The window never freezes: pressing a command holds the window's thread for no more than the budget, over a board
/// shaped as one is after weeks of projects. Every command is in CommandBudget.txt, so a new one is measured, or is
/// said there not to be.
/// </summary>
[TestFixture]
[NonParallelizable]
public class CommandBudgetTests
{
    private const int Presses = 3;

    private SyntheticDataFolder _fixture = null!;
    private StagedShell _shell = null!;
    private double _allowed;

    public static IEnumerable<string> Measured() =>
        new CommandBudgetList().Entries.Where(entry => entry.Value != CommandBudgetList.NotMeasured).Select(entry => entry.Key);

    [OneTimeSetUp]
    public void Build()
    {
        _fixture = SyntheticDataFolder.CreateWithVerifiers();
        _shell = new StagedShell(_fixture.Paths);
        _shell.Shell.ReadOffThread = read => Task.Run(read);
        _shell.Shell.CardStarts.OffThread = open => Task.Run(open);
        _shell.Shell.WorktreeStarts.OffThread = prepare => Task.Run(prepare);
        _allowed = WindowThreadBudgetTests.Allowed();
    }

    [OneTimeTearDown]
    public void Finish()
    {
        _shell.Dispose();
        _fixture.Dispose();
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
            entry.Value is not (CommandBudgetList.Board or CommandBudgetList.Project or CommandBudgetList.NotMeasured)), Is.Empty);
    }

    [TestCaseSource(nameof(Measured))]
    public void ACommand_GivesTheWindowBack_WithinTheBudget(string name)
    {
        double fastest = double.MaxValue;

        for (int press = 0; press < Presses; press++)
        {
            Prepare(new CommandBudgetList().Entries[name]);
            (ICommand command, object? parameter) = Pressable(name);

            Stopwatch held = Stopwatch.StartNew();
            _shell.Window.Run(() => command.Execute(parameter));
            fastest = Math.Min(fastest, held.Elapsed.TotalMilliseconds);
            _shell.Window.Settle(TimeSpan.FromMilliseconds(100));
        }

        TestContext.Out.WriteLine($"{name}: {fastest:0} ms, allowed {_allowed:0}");
        Assert.That(fastest, Is.LessThanOrEqualTo(_allowed));
    }

    private ShellViewModel Shell => _shell.Shell;

    private WorkstreamCardViewModel Card => Shell.Board.Cards.First(card => !card.Workstream.IsArchived);

    // Each press starts from two cards selected and one in the drawer, on the board or in a project.
    private void Prepare(string where) => _shell.Window.Run(() =>
    {
        if (Shell.IsProjectOpen)
        {
            Shell.CloseProjectCommand.Execute(null);
        }

        foreach (WorkstreamCardViewModel card in Shell.Board.Cards)
        {
            card.IsSelected = false;
        }

        foreach (WorkstreamCardViewModel card in Shell.Board.Cards.Where(card => !card.Workstream.IsArchived).Take(2))
        {
            card.IsSelected = true;
        }

        Shell.SelectCardCommand.Execute(Card);

        if (where == CommandBudgetList.Project)
        {
            Shell.Board.ProjectCards.First().OpenCommand!.Execute(null);
        }
    });

    private (ICommand Command, object? Parameter) Pressable(string name)
    {
        string[] parts = name.Split('.');
        object owner = Owner(parts[0]);
        ICommand command = owner.GetType().GetProperty(parts[1])!.GetValue(owner) as ICommand
            ?? throw new AssertionException($"{name} is not set on the test board, so it cannot be pressed.");

        foreach (object? parameter in new object?[] { Card, "1", null })
        {
            if (command.CanExecute(parameter))
            {
                return (command, parameter);
            }
        }

        throw new AssertionException($"{name} cannot be pressed on the test board.");
    }

    private object Owner(string type) => type switch
    {
        nameof(ShellViewModel) => Shell,
        nameof(BoardViewModel) => Shell.Board,
        nameof(BoardSearchViewModel) => Shell.Board.Search,
        nameof(DetailDrawerViewModel) => Shell.Drawer,
        nameof(WorkstreamCardViewModel) => Card,
        nameof(ProjectCardViewModel) => Shell.Board.ProjectCards.First(),
        nameof(ProjectViewModel) => Shell.ProjectView ?? throw new AssertionException("No project is open on the test board."),
        _ => throw new AssertionException($"The tests have no {type} to press a command of."),
    };

    private static IEnumerable<string> Offered() =>
        new[] { typeof(ShellViewModel).Assembly, typeof(Theseus.ViewModels.Primitives.Command).Assembly }
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsClass && type.IsPublic)
            .SelectMany(type => type.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.DeclaredOnly)
                .Where(property => typeof(ICommand).IsAssignableFrom(property.PropertyType))
                .Select(property => $"{type.Name}.{property.Name}"));
}
