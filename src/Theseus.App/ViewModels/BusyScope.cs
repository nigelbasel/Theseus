namespace Theseus.App.ViewModels;

/// <summary>A job named on the busy line until disposed.</summary>
public sealed class BusyScope : IDisposable
{
    private readonly IDisposable? _shown;
    private readonly Action _ended;
    private readonly Action<string>? _say;
    private bool _disposed;

    /// <summary>Ends what <paramref name="shown"/> began, then calls <paramref name="ended"/>; <paramref name="say"/> renames the job.</summary>
    public BusyScope(IDisposable? shown, Action ended, Action<string>? say = null)
    {
        _shown = shown;
        _ended = ended;
        _say = say;
    }

    /// <summary>Names what the job is doing now, such as the next of several starts.</summary>
    public void Say(string what)
    {
        if (!_disposed)
        {
            _say?.Invoke(what);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _shown?.Dispose();
        _ended();
    }
}
