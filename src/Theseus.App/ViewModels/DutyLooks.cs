using System.Windows.Threading;

namespace Theseus.App.ViewModels;

// The duties are looked at on a timer for as long as there are duties; once stopped, nothing outlives the shell that started it.
internal sealed class DutyLooks(TimeSpan every)
{
    private DispatcherTimer? _timer;

    public bool IsLooking => _timer is { IsEnabled: true };

    public bool Start(Action look)
    {
        if (_timer is not null)
        {
            return false;
        }

        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = every };
        _timer.Tick += (_, _) => look();
        _timer.Start();

        return true;
    }

    public void Stop()
    {
        _timer?.Stop();
        _timer = null;
    }
}
