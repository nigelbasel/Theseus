using System.ComponentModel;

namespace Theseus.ViewModels.Primitives;

/// <summary>A command backed by a delegate, which says by itself when it may have become able or unable to run.</summary>
public sealed class Command : CommandBase
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    /// <summary>Creates a command.</summary>
    /// <param name="execute">What it does.</param>
    /// <param name="canExecute">Whether it can run just now; null when it always can.</param>
    /// <param name="owner">The view model whose changes may change the answer, or null.</param>
    public Command(Action<object?> execute, Func<object?, bool>? canExecute = null, INotifyPropertyChanged? owner = null)
        : base(owner)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    /// <summary>Creates a command whose press is under way until the task it starts is done, whatever the task waits for between its jobs.</summary>
    /// <param name="execute">What it does.</param>
    /// <param name="canExecute">Whether it can run just now; null when it always can.</param>
    /// <param name="owner">The view model whose changes may change the answer, or null.</param>
    public Command(Func<object?, Task> execute, Func<object?, bool>? canExecute = null, INotifyPropertyChanged? owner = null)
        : base(owner)
    {
        _execute = async parameter =>
        {
            using IDisposable? press = CommandPress.Current?.Hold();
            await execute(parameter);
        };
        _canExecute = canExecute;
    }

    /// <inheritdoc />
    public override bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;

    /// <inheritdoc />
    protected override void Run(object? parameter) => _execute(parameter);
}
