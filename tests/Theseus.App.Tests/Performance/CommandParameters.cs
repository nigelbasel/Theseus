using Theseus.App.ViewModels;
using Theseus.Model.Repos;
using Theseus.Model.Reporting.Time;

namespace Theseus.Tests.Performance;

/// <summary>What a test gives a command when it presses it, as the button or menu it is bound to would: the first it can be pressed with is used.</summary>
internal static class CommandParameters
{
    public static IEnumerable<object?> For(string command, ShellViewModel shell)
    {
        if (command == "StandupViewModel.OpenLinkCommand")
        {
            return ["https://example.com"];
        }

        if (command == "StandupViewModel.SelectTabCommand")
        {
            return [shell.Standup.Tabs.LastOrDefault()];
        }

        if (command == "ShellViewModel.ArchiveCardCommand")
        {
            return [CommandStates.ChosenIn(shell)];
        }

        WorkstreamCardViewModel? shown = shell.Board.ShownCards.FirstOrDefault(card => card.IsSelected) ?? shell.Board.ShownCards.FirstOrDefault() ?? shell.Board.Cards.FirstOrDefault();

        return
        [
            shell.Board.Cards.FirstOrDefault(card => card.IsLive) ?? shown, shown, "1", null, shell.Sessions.Sessions.FirstOrDefault(), shell.Drawer,
            shell.Settings.HoldoutRows.FirstOrDefault(row => !row.IsAdHoc), new PullRequestLink(7, "https://example.com/pull/7"), TimeMeasure.Attended,
        ];
    }
}
