using System.Windows.Threading;

namespace Theseus.App.Composition;

public sealed class WiringSteps(Action<string> say)
{
    public async Task Run(params IReadOnlyList<(string Doing, Action Work)> steps)
    {
        foreach ((string doing, Action work) in steps)
        {
            say(doing);
            await Dispatcher.Yield(DispatcherPriority.Background);
            work();
        }
    }
}
