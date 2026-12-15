using Theseus.Model.Stopping;

namespace Theseus.App.ViewModels;

/// <summary>Removes the stop requests and tells past their time, listing them off the window's thread.</summary>
internal sealed class ExpirySweep(ShellStores stores, Func<PendingStopRequest, bool> isFinished, Action then)
{
    public Func<Action> Reading(DateTimeOffset now) => () =>
    {
        bool stops = stores.StopRequests.HasExpired(now);
        bool tells = stores.Tells.HasExpired(now);

        return () =>
        {
            if (stops)
            {
                stores.StopRequests.Sweep(now, isFinished);
            }

            if (tells)
            {
                stores.Tells.Sweep(now, _ => true);
            }

            then();
        };
    };
}
