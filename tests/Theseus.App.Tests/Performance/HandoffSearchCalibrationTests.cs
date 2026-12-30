namespace Theseus.Tests.Performance;

[TestFixture]
[NonParallelizable]
public class HandoffSearchCalibrationTests
{
    [Test]
    public void TheHandoffSearch_IsTimedAgainstListingTheFoldersItSearches_NotAgainstWorkInMemory()
    {
        using SyntheticDataFolder fixture = SyntheticDataFolder.Create();
        using PerformanceMeasures measures = new(fixture.Paths);

        Measure search = measures.All().Single(measure => measure.Name == "handoff search");

        Assert.That(search.Calibration?.Name, Is.EqualTo("folder listing"));
    }
}
