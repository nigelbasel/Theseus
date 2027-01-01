using Theseus.Model.Domain;

namespace Theseus.Model.Abstractions;

/// <summary>The append-only history of launch attempts.</summary>
public interface IRunLog
{
    /// <summary>Appends one run.</summary>
    void Append(SessionRun run);

    /// <summary>Appends the endings of runs already recorded, all in one write.</summary>
    void AppendEnd(params IReadOnlyList<RunEnd> ends);

    /// <summary>
    /// Reads every run that can still be understood, oldest first, with each ending already folded
    /// onto the run it belongs to. Callers never see the two shapes of line the file holds.
    /// </summary>
    IReadOnlyList<SessionRun> Read();
}
