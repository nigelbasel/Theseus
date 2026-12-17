using Theseus.Model.Reporting.Time;

namespace Theseus.App.ViewModels;

/// <summary>The recorded time shown on cards and headings: added up away from the window's thread, and only shown on it.</summary>
public sealed class TimeFigures
{
    private bool _isReading;

    public event EventHandler? Changed;

    public Func<TimeRange, TimeData> Records { get; set; } = _ => TimeData.Empty;

    public Func<TimeTotals> AddUp { get; set; } = () => TimeTotals.None;

    public Func<Func<TimeTotals>, Task<TimeTotals>> OffThread { get; set; } = read => Task.FromResult(read());

    public TimeTotals Totals { get; private set; } = TimeTotals.None;

    public async Task ReadAsync()
    {
        if (_isReading)
        {
            return;
        }

        _isReading = true;

        try
        {
            Totals = await OffThread(AddUp);
            Changed?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            _isReading = false;
        }
    }

    public void Show(BoardViewModel board)
    {
        ArgumentNullException.ThrowIfNull(board);

        foreach (WorkstreamCardViewModel card in board.Cards)
        {
            card.Time = Totals.ForCard(card.Key);
        }

        foreach (ProjectCardViewModel project in board.ProjectCards)
        {
            project.Time = Totals.ForProject(project.Name);
        }
    }
}
