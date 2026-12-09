using System.Windows.Input;
using Theseus.ViewModels.Primitives;

namespace Theseus.App.ViewModels;

/// <summary>
/// Focus lead on a project's card, Ctrl+L and the Project menu: brings the lead's terminal forward while it has a session.
/// With none, it says so and offers Start the project, naming the project's stop when it is stopped, rather than doing
/// nothing.
/// </summary>
public sealed class LeadFocus
{
    private readonly ProjectCardViewModel _project;
    private readonly WorkstreamCardViewModel? _lead;
    private readonly ICommand _focus;
    private readonly Func<string, string, string, bool> _confirm;
    private readonly Action<string> _notice;

    /// <summary>Creates Focus lead for a project card.</summary>
    /// <param name="project">The project's card, for its title, its standing and Start the project.</param>
    /// <param name="lead">Its lead card, or null when it has none on the board.</param>
    /// <param name="focus">Focus on a card, given the card.</param>
    /// <param name="confirm">Asks once: caption, question and the action button; true to go on.</param>
    /// <param name="notice">The status bar, for why Start the project cannot run.</param>
    public LeadFocus(ProjectCardViewModel project, WorkstreamCardViewModel? lead, ICommand focus,
        Func<string, string, string, bool> confirm, Action<string> notice)
    {
        _project = project;
        _lead = lead;
        _focus = focus;
        _confirm = confirm;
        _notice = notice;
    }

    /// <summary>What Focus lead does, or why it cannot.</summary>
    public string ToolTip => _lead is null ? "This project has no lead card on the board"
        : HasSession ? $"Bring {_lead.Title}'s terminal forward"
        : $"{_lead.Title} is not running: Focus lead offers to start {_project.Title}";

    /// <summary>The question Focus lead asks when the lead is not running.</summary>
    public string Question => _project.Standing is { IsHeld: true } standing
        ? $"{_lead?.Title} is not running. {standing.Hold} Start {_project.Title}?"
        : $"{_lead?.Title} is not running. Start {_project.Title}?";

    private bool HasSession => _lead is not null && _focus.CanExecute(_lead);

    /// <summary>The command: enabled whenever the project has a lead card.</summary>
    public Command NewCommand(System.ComponentModel.INotifyPropertyChanged owner) => new(_ => Run(), _ => _lead is not null, owner);

    /// <summary>Focuses the lead, or offers Start the project when it has no session.</summary>
    public void Run()
    {
        if (_lead is null)
        {
            return;
        }

        if (HasSession)
        {
            _focus.Execute(_lead);

            return;
        }

        if (!_confirm("Focus lead", Question, "Start the project"))
        {
            return;
        }

        if (_project.StartCommand is { } start && start.CanExecute(null))
        {
            start.Execute(null);
        }
        else
        {
            _notice(_project.WhyStartCannotRun(null));
        }
    }
}
