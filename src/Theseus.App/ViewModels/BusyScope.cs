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

    /// <summary>A job no line shows.</summary>
    public static BusyScope Unshown => new(null, () => { });

    /// <summary>Names what the job is doing now, such as the next of several starts.</summary>
    public void Say(string what)
    {
        if (!_disposed)
        {
            _say?.Invoke(what);
        }
    }

    /// <summary>Runs <paramref name="work"/> in the background as part of this job.</summary>
    public Task<T> Run<T>(Func<T> work)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return Task.Run(work);
    }

    /// <summary>Runs asynchronous <paramref name="work"/> in the background as part of this job.</summary>
    public Task<T> Run<T>(Func<Task<T>> work)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return Task.Run(work);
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
