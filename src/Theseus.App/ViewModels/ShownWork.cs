namespace Theseus.App.ViewModels;

/// <summary>
/// Where the app starts background work. It cannot be started without naming what it does, so the busy line always says
/// what is under way.
/// </summary>
/// <param name="line">The busy line the work is named on.</param>
public sealed class ShownWork(BusyLineViewModel line)
{
    /// <summary>Work shown on a line of its own, for a view model no window shows.</summary>
    public static ShownWork Unshown => new(new BusyLineViewModel());

    /// <summary>Names work that is asynchronous already, and needs no thread of its own, until the scope is disposed.</summary>
    public BusyScope Begin(string what) => line.Begin(what);

    /// <summary>Does <paramref name="work"/> every <paramref name="period"/> in the background, named <paramref name="what"/> on the busy line each time.</summary>
    public IAsyncDisposable Every(string what, TimeSpan first, TimeSpan period, Action work)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(what);

        return new Timer(_ =>
        {
            using BusyScope shown = line.Begin(what);
            work();
        }, null, first, period);
    }

    /// <summary>Runs <paramref name="work"/> in the background, named <paramref name="what"/> on the busy line until it is done.</summary>
    public async Task<T> Run<T>(string what, Func<T> work)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(what);
        using BusyScope shown = line.Begin(what);

        return await shown.Run(work);
    }

    /// <summary>Runs <paramref name="work"/> in the background, named <paramref name="what"/> on the busy line until it is done.</summary>
    public Task Run(string what, Action work) => Run(what, () =>
    {
        work();

        return true;
    });

    /// <summary>Runs asynchronous <paramref name="work"/> in the background, named <paramref name="what"/> on the busy line until it is done.</summary>
    public async Task<T> Run<T>(string what, Func<Task<T>> work)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(what);
        using BusyScope shown = line.Begin(what);

        return await shown.Run(work);
    }

    /// <summary>Runs asynchronous <paramref name="work"/> in the background, named <paramref name="what"/> on the busy line until it is done.</summary>
    public Task Run(string what, Func<Task> work) => Run(what, async () =>
    {
        await work().ConfigureAwait(false);

        return true;
    });
}
