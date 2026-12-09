using System.Windows.Threading;
using Theseus.Model.Mcp;

namespace Theseus.App.Services;

/// <summary>
/// gates() and accept_spec from the MCP server's threads (1.1e AC 28): each runs on the UI thread, as the board's own
/// reads do, and the session waits for at most the board's patience, as for the workstream tools. An acceptance the board
/// is too busy to take at once is kept as soon as it is free, never dropped, and its outcome is told to the caller's card.
/// </summary>
public sealed class DispatchedSpecGates : ISpecGates
{
    private readonly ISpecGates _inner;
    private readonly Dispatcher _dispatcher;
    private readonly BoardPatience _patience;
    private readonly Action<string, string> _told;

    /// <summary>Creates them over the board's own; <paramref name="told"/> carries a late acceptance's outcome to the caller's card.</summary>
    public DispatchedSpecGates(ISpecGates inner, Dispatcher dispatcher, BoardPatience patience, Action<string, string> told)
    {
        _inner = inner;
        _dispatcher = dispatcher;
        _patience = patience;
        _told = told;
    }

    /// <inheritdoc />
    public string Gates(string callerKey) =>
        OnBoard(() => _inner.Gates(callerKey)) ?? "The board is busy and did not answer in time: ask again shortly.";

    /// <inheritdoc />
    public string? ReportAcceptance(string callerKey, string slug, string version, string ownerWords)
    {
        DispatcherOperation<string?> operation = _dispatcher.InvokeAsync(() => _inner.ReportAcceptance(callerKey, slug, version, ownerWords));

        if (operation.Wait(_patience.Wait) == DispatcherOperationStatus.Completed)
        {
            return operation.Result;
        }

        _ = operation.Task.ContinueWith(landed => _told(callerKey, landed.Status == TaskStatus.RanToCompletion
                ? landed.Result is { } refusal ? $"The acceptance of {slug} {version} was not kept: {refusal}" : $"The acceptance of {slug} {version} was kept."
                : $"The acceptance of {slug} {version} was not kept: {landed.Exception?.GetBaseException().Message ?? "the board did not take it"}."),
            CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);

        return "The board is busy, so the acceptance is under way and is kept as soon as it is free. Do not send it again: gates() shows it once kept.";
    }

    private string? OnBoard(Func<string> call)
    {
        DispatcherOperation<string> operation = _dispatcher.InvokeAsync(call);

        if (operation.Wait(_patience.Wait) == DispatcherOperationStatus.Completed)
        {
            return operation.Result;
        }

        operation.Abort();

        return null;
    }
}
