namespace Theseus.ViewModels.Primitives;

/// <summary>
/// One press of a command, with the work it started. What is awaited on the way belongs to the press too, so a button can
/// show that its work is under way until the last of it has landed.
/// </summary>
public sealed class CommandPress
{
    private static readonly AsyncLocal<CommandPress?> Now = new();

    private readonly Lock _gate = new();
    private readonly CommandPress? _within;
    private IDisposable? _heldWithin;
    private bool _isRunning = true;
    private int _works;

    internal CommandPress() => _within = Now.Value;

    /// <summary>Told of each press before its command runs, on the thread that runs it, a command another command runs included.</summary>
    public static event Action<CommandPress>? Pressed;

    /// <summary>Raised on whichever thread it happens on, as the first work begins and as the last ends.</summary>
    public event Action? Changed;

    /// <summary>The press whose command is running here, or whose work this is; null outside one.</summary>
    public static CommandPress? Current => Now.Value;

    /// <summary>Whether work it started is under way.</summary>
    public bool IsUnderWay
    {
        get
        {
            lock (_gate)
            {
                return _works > 0;
            }
        }
    }

    /// <summary>Counts work as this press's until disposed; null once the press is over, since what follows is not its work.</summary>
    public IDisposable? Hold()
    {
        lock (_gate)
        {
            if (!_isRunning && _works == 0)
            {
                return null;
            }

            if (_works++ > 0)
            {
                return new Held(this);
            }

            _heldWithin = _within?.Hold();
        }

        Changed?.Invoke();

        return new Held(this);
    }

    internal void Run(Action execute)
    {
        Pressed?.Invoke(this);
        Now.Value = this;

        try
        {
            execute();
        }
        finally
        {
            Now.Value = _within;

            lock (_gate)
            {
                _isRunning = false;
                LetGoIfOver();
            }
        }
    }

    private void Release()
    {
        IDisposable? within;

        lock (_gate)
        {
            if (--_works > 0)
            {
                return;
            }

            within = _heldWithin;
            _heldWithin = null;
        }

        Changed?.Invoke();
        within?.Dispose();

        lock (_gate)
        {
            LetGoIfOver();
        }
    }

    // A timer first made during a press keeps the press for as long as it runs, and must not keep the window's elements with it.
    private void LetGoIfOver()
    {
        if (!_isRunning && _works == 0)
        {
            Changed = null;
        }
    }

    private sealed class Held(CommandPress press) : IDisposable
    {
        private int _isReleased;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _isReleased, 1) == 0)
            {
                press.Release();
            }
        }
    }
}
