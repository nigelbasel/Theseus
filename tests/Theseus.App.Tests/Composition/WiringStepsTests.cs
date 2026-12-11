using System.Windows.Threading;
using Theseus.App.Composition;
using Theseus.Tests.Windows;

namespace Theseus.Tests.Composition;

[TestFixture]
[Apartment(ApartmentState.STA)]
public class WiringStepsTests
{
    [Test]
    public void BetweenSteps_TheWindowAnswers_AndEachIsNamedBeforeItRuns()
    {
        List<string> happened = [];
        SynchronizationContext? before = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));

        try
        {
            _ = new WiringSteps(doing => happened.Add($"says {doing}")).Run(
                ("first", () =>
                {
                    happened.Add("first");
                    Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Input, () => happened.Add("a click"));
                }),
                ("second", () => happened.Add("second")));

            DialogHost.Pump();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(before);
        }

        Assert.That(happened, Is.EqualTo(new[] { "says first", "first", "says second", "a click", "second" }));
    }
}
