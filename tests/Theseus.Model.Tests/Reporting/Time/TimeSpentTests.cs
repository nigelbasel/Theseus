using Theseus.Model.Reporting.Time;

namespace Theseus.Tests.Reporting.Time;

[TestFixture]
public sealed class TimeSpentTests
{
    [Test]
    public void ItsText_SaysBothClocks_InHours() =>
        Assert.That(new TimeSpent(1.24, 6.5).Text, Is.EqualTo("You 1.2 h · Sessions 6.5 h"));

    [Test]
    public void WithNoTimeRecorded_ItSaysNothing() => Assert.That(TimeSpent.None.Text, Is.Empty);

    [Test]
    public void AttendedTimePartlyMeasured_SaysItMayBeMore() =>
        Assert.That(new TimeSpent(1.2, 6.5) { AttendedIsPartlyMeasured = true }.Text, Is.EqualTo("You 1.2 h or more · Sessions 6.5 h"));

    [Test]
    public void NoAttendedTime_WhereItWasNotMeasured_IsNeverShownAsZero() =>
        Assert.That(new TimeSpent(0, 6.5) { AttendedIsPartlyMeasured = true }.Text, Is.EqualTo("You not measured · Sessions 6.5 h"));

    [Test]
    public void Adding_AddsEachClockToItsOwn() => Assert.That(new TimeSpent(1, 2).Plus(new TimeSpent(3, 4)), Is.EqualTo(new TimeSpent(4, 6)));

    [Test]
    public void Adding_APartlyMeasuredFigure_MakesTheSumPartlyMeasured() =>
        Assert.That(new TimeSpent(1, 2).Plus(new TimeSpent(3, 4) { AttendedIsPartlyMeasured = true }).AttendedIsPartlyMeasured, Is.True);
}
