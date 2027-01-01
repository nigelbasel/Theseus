using Theseus.Model.Abstractions;
using Theseus.Model.Domain;

namespace Theseus.Tests.Performance;

/// <summary>
/// The run log, telling <see cref="WatchedReads"/> of each read that goes through the whole log. It keeps what it last read,
/// so a second read costs nothing until a run is added.
/// </summary>
internal sealed class WatchedRuns(IRunLog runs, WatchedReads watch) : IRunLog
{
    private IReadOnlyList<SessionRun>? _last;

    public void Append(SessionRun run) => runs.Append(run);

    public void AppendEnd(params IReadOnlyList<RunEnd> ends) => runs.AppendEnd(ends);

    public IReadOnlyList<SessionRun> Read()
    {
        IReadOnlyList<SessionRun> read = runs.Read();

        if (!ReferenceEquals(Interlocked.Exchange(ref _last, read), read))
        {
            watch.Reading("IRunLog.Read");
        }

        return read;
    }
}
