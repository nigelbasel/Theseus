using Theseus.App.ViewModels;

namespace Theseus.Tests.ViewModels;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class DutyLooksTests
{
    [Test]
    public void Started_ItLooks_OnceOnly_AndStopped_ItLooksNoMore()
    {
        DutyLooks looks = new(TimeSpan.FromSeconds(30), () => [], _ => DutyWaits.None, _ => { }, _ => Task.CompletedTask);

        Assert.That((looks.Start(), looks.IsLooking, looks.Start()), Is.EqualTo((true, true, false)));

        looks.Stop();

        Assert.That((looks.IsLooking, looks.Start()), Is.EqualTo((false, true)), "a stopped look can start again");
        looks.Stop();
    }
}
