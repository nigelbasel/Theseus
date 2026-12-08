using Theseus.App.ViewModels;

namespace Theseus.Tests.ViewModels;

[TestFixture]
public class BusyLineTests
{
    [Test]
    public void TwoJobsAtOnce_NameTheLatest_AndCountTheOther()
    {
        BusyLineViewModel line = new();

        using BusyScope starting = line.Begin("Starting 1 of 3 in the API project…");
        using BusyScope reading = line.Begin("Reading the board: projects…");

        Assert.That(line.Text, Is.EqualTo("Reading the board: projects… (and 1 more)"));
    }

    [Test]
    public void AJobEnding_ShowsTheOneStillUnderWay_AndTheLastEndingClearsTheLine()
    {
        BusyLineViewModel line = new();
        BusyScope starting = line.Begin("Starting 1 of 3…");
        BusyScope reading = line.Begin("Reading the board: projects…");

        reading.Dispose();
        string meanwhile = line.Text;
        starting.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(meanwhile, Is.EqualTo("Starting 1 of 3…"));
            Assert.That(line.Text, Is.Empty);
            Assert.That(line.IsBusy, Is.False);
        });
    }

    [Test]
    public void AJobInTheBackground_DoesNotShowTheWindowAsWaiting()
    {
        BusyLineViewModel line = new();
        int waits = 0;
        line.ShowBusy = () =>
        {
            waits++;

            return new BusyScope(null, () => { });
        };

        using BusyScope background = line.Begin("Reading the board: projects…");

        Assert.Multiple(() =>
        {
            Assert.That(waits, Is.Zero, "nothing waits for background work, so the cursor says nothing");
            Assert.That(line.IsBusy, Is.True);
        });
    }

    [Test]
    public void AJobCanBeRenamed_AsItMovesOn()
    {
        BusyLineViewModel line = new();
        using BusyScope starting = line.Begin("Starting 1 of 3…");

        starting.Say("Starting 2 of 3…");

        Assert.That(line.Text, Is.EqualTo("Starting 2 of 3…"));
    }
}
