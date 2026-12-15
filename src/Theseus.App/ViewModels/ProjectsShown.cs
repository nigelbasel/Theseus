namespace Theseus.App.ViewModels;

/// <summary>
/// The reading the projects are laid out from. One asked for before a change, or before the reading now shown, is older
/// than what is on screen and is not shown. On the window's thread.
/// </summary>
public sealed class ProjectsShown
{
    private int _asked;
    private int _oldestToShow;

    public ProjectsReading? Reading { get; private set; }

    public bool IsLayingOut { get; private set; }

    /// <summary>Numbers a reading about to be made.</summary>
    public int Ask() => ++_asked;

    public bool Landed(int asked, ProjectsReading reading)
    {
        if (asked < _oldestToShow)
        {
            return false;
        }

        _oldestToShow = asked;
        Reading = reading;

        return true;
    }

    /// <summary>Puts a command's change into the reading shown, ahead of the readings already asked for.</summary>
    public void Change(Func<ProjectsReading, ProjectsReading> change)
    {
        _oldestToShow = _asked + 1;
        Reading = Reading is { } shown ? change(shown) : null;
    }

    public void LayOut(Action layOut)
    {
        bool nested = IsLayingOut;
        IsLayingOut = true;

        try
        {
            layOut();
        }
        finally
        {
            IsLayingOut = nested;
        }
    }
}
