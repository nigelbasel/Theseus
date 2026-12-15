using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>
/// Back and Forward through the history: shows the place gone to without recording it as a new jump, which is why the
/// shell asks <see cref="IsWalking"/> before it records one.
/// </summary>
public sealed class HistoryWalk(ViewHistory history, Action<ViewPlace> show, Action shown)
{
    /// <summary>True while a place from the history is being shown.</summary>
    public bool IsWalking { get; private set; }

    /// <summary>Shows the place before this one, if there is one.</summary>
    public void Back() => Show(history.Back());

    /// <summary>Shows the place after this one, if there is one.</summary>
    public void Forward() => Show(history.Forward());

    /// <summary>Shows a place without recording a jump to it; the caller records one if it is a jump.</summary>
    public void Show(ViewPlace? place)
    {
        if (place is null)
        {
            return;
        }

        IsWalking = true;

        try
        {
            show(place);
        }
        finally
        {
            IsWalking = false;
            shown();
        }
    }
}
