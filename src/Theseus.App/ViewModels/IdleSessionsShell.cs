using Theseus.Model.Links;
using Theseus.Model.Reporting;
using Theseus.Model.Stopping;
using Theseus.Model.Terminal;
using Theseus.Model.Worktrees;

namespace Theseus.App.ViewModels;

internal sealed class IdleSessionsShell
{
    public required ShellStores Stores { get; init; }

    public required Func<WorkstreamCardViewModel, string, string, bool> Tell { get; init; }

    public required Func<WorkstreamCardViewModel, StopStep?> StepOf { get; init; }

    public required Action<StopStep> AskToStop { get; init; }

    public required Func<StopStep, string, ConsoleTypingOutcome> Wake { get; init; }

    public required Func<WorkstreamCardViewModel, string, bool> IsLeftAlone { get; init; }

    public required Func<IReadOnlyList<Link>> Links { get; init; }

    public required Func<WorkstreamCardViewModel, MergedWork?> WorkOf { get; init; }

    public required Func<IGit> Git { get; init; }

    public required Func<Func<Action>, Task<Action>> OffThread { get; init; }

    public required Func<DateTimeOffset> Now { get; init; }
}
