using System.Windows.Threading;
using Theseus.App.ViewModels;
using Theseus.Model.Mcp;

namespace Theseus.App.Services;

/// <summary>
/// The board's workstream control, called from the MCP server's threads: each call is made on the UI thread, as the owner's
/// own buttons are, and does its slow work in the background. The session waits for the board's patience only; past it the session is told the change is under way,
/// and once the board has acted the calling card's events() say what happened. Work the board has queued is never
/// withdrawn, because it may already have started.
/// </summary>
public sealed class DispatchedWorkstreamControl : IWorkstreamControl
{
    private readonly IBoardWorkstreamControl _inner;
    private readonly Dispatcher _dispatcher;
    private readonly BoardPatience _patience;
    private readonly Action<string, string> _told;

    /// <summary>Creates the control over the board's own.</summary>
    /// <param name="inner">The board's own control.</param>
    /// <param name="dispatcher">The board's dispatcher.</param>
    /// <param name="patience">How long a session waits for the board.</param>
    /// <param name="told">Tells a card's events() the outcome of a change that finished after its tool answered.</param>
    public DispatchedWorkstreamControl(IBoardWorkstreamControl inner, Dispatcher dispatcher, BoardPatience patience, Action<string, string> told)
    {
        _inner = inner;
        _dispatcher = dispatcher;
        _patience = patience;
        _told = told;
    }

    /// <inheritdoc />
    public string? Start(string key, string? instruction, string caller) =>
        OnBoard(() => _inner.Start(key, instruction, caller), caller, $"The start of {key}");

    /// <inheritdoc />
    public string? Stop(string key, string caller) => OnBoard(() => _inner.Stop(key, caller), caller, $"The stop of {key}");

    /// <inheritdoc />
    public string? Pause(string key, string caller, string? reason) =>
        OnBoard(() => _inner.Pause(key, caller, reason), caller, $"The pause of {key}");

    /// <inheritdoc />
    public string? Resume(string key, string? instruction, string caller) =>
        OnBoard(() => _inner.Resume(key, instruction, caller), caller, $"The resume of {key}");

    private string? OnBoard(Func<Task<string?>> call, string caller, string what)
    {
        Task<string?> acting = _dispatcher.InvokeAsync(call).Task.Unwrap();

        if (_patience.Ended(acting))
        {
            return acting.GetAwaiter().GetResult();
        }

        _ = acting.ContinueWith(landed => _told(caller, landed.Status == TaskStatus.RanToCompletion
                ? landed.Result is { } notDone ? $"{what} was not done: {notDone}" : $"{what} was done once the board was free."
                : $"{what} did not finish: {landed.Exception?.GetBaseException().Message ?? "the board stopped first"}."),
            CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);

        throw new BoardBusyException("This is under way and takes longer than a call may wait. Do not ask again: "
                                     + "events() says whether it was done, and workstreams shows the card's state.");
    }
}
