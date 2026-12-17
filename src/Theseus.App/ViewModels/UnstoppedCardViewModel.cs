using System.Windows.Input;
using Theseus.Model.Projects;
using Theseus.ViewModels.Primitives;

namespace Theseus.App.ViewModels;

/// <summary>A card of a stopped or stopping project that has not yet stopped, as its project lists it: why, and Stop now.</summary>
/// <param name="card">The card and why.</param>
/// <param name="stopNow">Asks its session to stop again, cutting its turn or its wait short.</param>
public sealed class UnstoppedCardViewModel(UnstoppedCard card, Action stopNow)
{
    public string Key => card.Key;

    public string Title => card.Title;

    public string Why => card.Why ?? string.Empty;

    /// <summary>Stop now: off while its session is still opening, since there is nothing to ask yet.</summary>
    public ICommand StopNowCommand { get; } = new Command(_ => stopNow(), _ => card.CanStopNow);
}
