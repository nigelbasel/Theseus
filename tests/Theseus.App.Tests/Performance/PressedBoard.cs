using System.Windows.Input;
using NUnit.Framework.Internal;

namespace Theseus.Tests.Performance;

/// <summary>A board commands are pressed on, each in the state CommandBudget.txt gives it. It is taken from one state to the next, made again from its folder when it cannot be, and given a new folder when the old one has nothing left to press.</summary>
internal sealed class PressedBoard(Func<SyntheticDataFolder> make) : IDisposable
{
    private SyntheticDataFolder _folder = make();
    private StagedShell? _shell;
    private string? _state;
    private object _root = null!;

    public StagedShell Shell => _shell!;

    public (ICommand Command, object? Parameter) Ready(string name)
    {
        string state = new CommandBudgetList().Entries[name];

        if (_state == state && IsPutBack(state) && Tried(() => IsStillIn(state)) && Pressable(name) is { } ready)
        {
            return ready;
        }

        // An earlier press may have used up what this one needs, such as the only project, so the board is then made again.
        if (_shell is not null && Tried(() => Reach(state)) && Pressable(name) is { } reached)
        {
            return reached;
        }

        MakeAgain();

        if (Tried(() => Reach(state)) && Pressable(name) is { } again)
        {
            return again;
        }

        // What earlier presses deleted or decided is saved in the folder, so the cards this one needs may be gone from it.
        Discard();
        _folder = make();
        MakeAgain();
        Reach(state);

        return Pressable(name) ?? throw new AssertionException($"{name} cannot be pressed with {state}.");
    }

    /// <summary>Has the next command pressed on a board nothing has been pressed on.</summary>
    public void MakeAgain()
    {
        _shell?.Dispose();
        _shell = CommandStates.Stage(_folder.Paths);
        _state = null;
    }

    private static bool Tried(Func<bool> attempt)
    {
        // What fails here only says the board has to be made again, so it is kept out of the test's own result.
        using (new TestExecutionContext.IsolatedContext())
        {
            try
            {
                return attempt();
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    private bool Reach(string state)
    {
        _state = null;
        _root = CommandStates.All[state](new CommandStates(Shell));
        Assert.That(IsStillIn(state), Is.True, state);
        _state = state;

        return true;
    }

    // Every other state is reached afresh for each command: after one Pause, the next would press Unpause on the same card.
    private static bool IsPutBack(string state) => state is CommandBudgetList.Board or CommandBudgetList.Project;

    private bool IsStillIn(string state)
    {
        if (IsPutBack(state))
        {
            if (!Shell.Shell.Board.ProjectCards.Any())
            {
                return false;
            }

            new CommandStates(Shell).TwoTicked();

            if (state == CommandBudgetList.Project)
            {
                Shell.Window.Run(() => Shell.Shell.Board.ProjectCards.First().OpenCommand!.Execute(null));
            }
        }

        return true;
    }

    private (ICommand Command, object? Parameter)? Pressable(string name)
    {
        ReachableCommands reachable = new(_root);
        new PressAnswers(Shell).GiveTo(reachable.Shows);
        Assert.That(PressAnswers.Unanswered(reachable.Shows), Is.Empty, "a press that asks one of these ends there, since nobody answers it");

        foreach (ICommand command in reachable.Found.GetValueOrDefault(name) ?? [])
        {
            foreach (object? parameter in CommandParameters.For(name, Shell.Shell))
            {
                if (CanPress(command, parameter))
                {
                    return (command, parameter);
                }
            }
        }

        return null;
    }

    private static bool CanPress(ICommand command, object? parameter)
    {
        try
        {
            return command.CanExecute(parameter);
        }
        catch (Exception refused) when (refused is InvalidCastException or NullReferenceException)
        {
            return false;
        }
    }

    public void Dispose() => Discard();

    private void Discard()
    {
        _shell?.Dispose();
        _shell = null;
        _folder.Dispose();
    }
}
