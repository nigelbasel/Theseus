using Theseus.App.Services;
using Theseus.Model.Domain;
using Theseus.Model.Launching;
using Theseus.Model.Sessions;

namespace Theseus.App.ViewModels;

/// <summary>
/// The cards of one start that already had a tab of their own name with nothing running in it, from the tabs open before
/// the first of them opens. Reading every terminal's tabs takes hundreds of milliseconds, so <see cref="Look"/> is called
/// with the launch, off the window's thread; a terminal running elevated cannot be read, so this finds what it can.
/// </summary>
internal sealed class OldTabs(IReadOnlyList<Workstream> starting, IEnumerable<WorkstreamCardViewModel> cards, SessionRegistrySnapshot live,
    Func<IReadOnlyList<TerminalWindow>> terminals)
{
    private readonly IReadOnlyList<string> _occupied =
    [
        .. cards.Where(card => card.IsLive && !starting.Any(each => string.Equals(each.Key, card.Key, StringComparison.OrdinalIgnoreCase)))
            .Select(card => card.Title),
    ];

    private IReadOnlyList<string>? _titles;

    /// <summary>Reads the tabs, the first time it is asked.</summary>
    public void Look() => _titles ??= [.. terminals().SelectMany(window => window.Tabs)];

    /// <summary>What a start says of the older tabs of the cards that <paramref name="started"/>, or null when there are none.</summary>
    public string? Line(IReadOnlySet<string> started) => StartNotice.OldTabLine(
        [.. AbandonedTabs.Among(starting, _titles ?? [], live, _occupied).Where(each => started.Contains(each.Key)).Select(each => each.Title)]);
}
