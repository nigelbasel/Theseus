using System.Collections.Concurrent;
using System.Diagnostics;

namespace Theseus.Infrastructure.Platform.Edge;

/// <summary>
/// Runs Microsoft Edge headless with no network: every host name fails to resolve and every request goes to a proxy
/// that is not there. Only the Edge it started, with its own throwaway profile, is ever stopped.
/// </summary>
public sealed class HeadlessEdge
{
    private static readonly TimeSpan LongestEnding = TimeSpan.FromMinutes(1);

    private readonly string _folder;
    private readonly TimeSpan _timeout;
    private readonly string _doing;
    private readonly Func<string, Exception> _failure;
    private Task _ending = Task.CompletedTask;

    /// <summary>Creates the runner.</summary>
    /// <param name="folder">The folder Edge runs in.</param>
    /// <param name="timeout">How long one run may take before Edge is stopped.</param>
    /// <param name="doing">What Edge is run for, as "to draw the diagrams", for the reason given when it takes too long.</param>
    /// <param name="failure">Makes the exception that says, in plain words, why Edge could not do its work.</param>
    public HeadlessEdge(string folder, TimeSpan timeout, string doing, Func<string, Exception> failure)
    {
        _folder = folder ?? throw new ArgumentNullException(nameof(folder));
        _timeout = timeout;
        _doing = doing ?? throw new ArgumentNullException(nameof(doing));
        _failure = failure ?? throw new ArgumentNullException(nameof(failure));
    }

    /// <summary>The arguments every run starts with: headless, offline, in the given profile.</summary>
    public IReadOnlyList<string> LockedDown(string profile) =>
    [
        "--headless=new", "--disable-gpu", "--no-first-run", "--no-default-browser-check", "--disable-sync",
        "--disable-background-networking", "--disable-component-update", "--disable-extensions", "--disable-default-apps",
        "--host-resolver-rules=MAP * ~NOTFOUND", "--proxy-server=127.0.0.1:9", "--proxy-bypass-list=<-loopback>",
        $"--user-data-dir={profile}",
    ];

    /// <summary>Runs Edge with the arguments until it finishes its work, and returns what it wrote to its output.</summary>
    /// <param name="edge">Where msedge.exe is.</param>
    /// <param name="arguments">What it is run with.</param>
    /// <param name="finishes">
    /// Whether a line Edge wrote says its work is complete: Edge can take minutes to exit after that, so it is ended instead.
    /// </param>
    /// <param name="cancellation">Stops the run.</param>
    public async Task<string> RunAsync(string edge, IReadOnlyList<string> arguments, Func<EdgeStream, string, bool> finishes, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(finishes);

        ProcessStartInfo start = new(edge)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = _folder,
        };

        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        await _ending.WaitAsync(cancellation).ConfigureAwait(false);
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(_timeout);
        Process process = Started(start);
        ConcurrentQueue<string> output = new ConcurrentQueue<string>();
        Task<bool> written = ReadAsync(process.StandardOutput, line =>
        {
            output.Enqueue(line);

            return finishes(EdgeStream.Output, line);
        }, limit.Token);
        Task<bool> errors = ReadAsync(process.StandardError, line => finishes(EdgeStream.Errors, line), limit.Token);

        try
        {
            Task<bool> first = await Task.WhenAny(written, errors).ConfigureAwait(false);

            if (!await first.ConfigureAwait(false) && !await (first == written ? errors : written).ConfigureAwait(false))
            {
                await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            }

            return string.Join(Environment.NewLine, output);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw _failure($"Edge took longer than {_timeout.TotalSeconds:0} seconds {_doing}.");
        }
        finally
        {
            _ending = Task.Run(() => EndAsync(process), CancellationToken.None);
            _ = Task.WhenAll(written, errors).ContinueWith(ended => _ = ended.Exception, TaskScheduler.Default);
        }
    }

    private static async Task<bool> ReadAsync(StreamReader reader, Func<string, bool> finishes, CancellationToken cancellation)
    {
        while (await reader.ReadLineAsync(cancellation).ConfigureAwait(false) is { } line)
        {
            if (finishes(line))
            {
                return true;
            }
        }

        return false;
    }

    private Process Started(ProcessStartInfo start)
    {
        try
        {
            return Process.Start(start) ?? throw _failure("Microsoft Edge did not start.");
        }
        catch (System.ComponentModel.Win32Exception refused)
        {
            throw _failure($"Microsoft Edge did not start: {refused.Message}");
        }
    }

    private static async Task EndAsync(Process process)
    {
        using (process)
        {
            try
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync().WaitAsync(LongestEnding).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is InvalidOperationException or AggregateException
                or System.ComponentModel.Win32Exception or TimeoutException)
            {
            }
        }
    }
}
