using System.IO;
using Serilog;
using Serilog.Core;

namespace Theseus.App.Services;

/// <summary>
/// The load log: one line per sample of the machine's load, in a daily file beside the main log and in its line shape,
/// so a recorded day can be read beside Theseus's own figures and summarised.
/// </summary>
public sealed class LoadLog : IDisposable
{
    /// <summary>Each line's shape: the main log's, from a source of its own.</summary>
    public const string LineTemplate = "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff}] [{Level}] <Load> {Message:lj}{NewLine}";

    private readonly Logger? _logger;

    /// <summary>Writes to <c>load-YYYYMMDD.log</c> in <paramref name="directory"/>; to nowhere when it is null.</summary>
    public LoadLog(string? directory)
    {
        if (directory is null)
        {
            return;
        }

        _logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(Path.Combine(directory, "load-.log"), rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14,
                shared: true, outputTemplate: LineTemplate)
            .CreateLogger();
    }

    /// <summary>Writes one sample's line.</summary>
    public void Write(string line) => _logger?.Information("{Line:l}", line);

    /// <inheritdoc />
    public void Dispose() => _logger?.Dispose();
}
