using Theseus.Model.Abstractions;
using Theseus.Model.Domain;

namespace Theseus.Tests.Windows;

/// <summary>A run log with nothing in it and that keeps nothing, for a drawer built in a window test.</summary>
internal sealed class NoRunLog : IRunLog
{
    public void Append(SessionRun run)
    {
    }

    public void AppendEnd(params IReadOnlyList<RunEnd> ends)
    {
    }

    public IReadOnlyList<SessionRun> Read() => [];
}
