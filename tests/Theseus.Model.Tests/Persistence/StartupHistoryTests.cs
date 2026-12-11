using Theseus.Model.Diagnostics;
using Theseus.Model.Persistence;

namespace Theseus.Tests.Persistence;

[TestFixture]
public class StartupHistoryTests
{
    private string _file = null!;

    [SetUp]
    public void SetUp() => _file = Path.Combine(Directory.CreateTempSubdirectory("theseus-starts").FullName, "start-times.jsonl");

    [TearDown]
    public void TearDown() => Directory.Delete(Path.GetDirectoryName(_file)!, recursive: true);

    private StartupHistory History() => new(new JsonLinesLog<StartupTimes>(_file));

    private void Started(int seconds) => History().Add(new StartupTimes(DateTimeOffset.UnixEpoch,
        new Dictionary<string, TimeSpan> { ["Opening the board…"] = TimeSpan.FromSeconds(seconds) }));

    [Test]
    public void BeforeAnyStart_NothingIsUsual() => Assert.That(History().Usual(), Is.Empty);

    [Test]
    public void OneSlowStart_DoesNotBecomeUsual()
    {
        Started(4);
        Started(5);
        Started(200);

        Assert.That(History().Usual()["Opening the board…"], Is.EqualTo(TimeSpan.FromSeconds(5)));
    }

    [Test]
    public void OnlyTheLastTenStarts_Count()
    {
        Enumerable.Repeat(1, 20).Concat(Enumerable.Repeat(9, 10)).ToList().ForEach(Started);

        Assert.That(History().Usual()["Opening the board…"], Is.EqualTo(TimeSpan.FromSeconds(9)));
    }

    [Test]
    public void ADamagedLine_IsPassedOver()
    {
        Started(4);
        File.AppendAllText(_file, "{}\n");

        Assert.That(History().Usual()["Opening the board…"], Is.EqualTo(TimeSpan.FromSeconds(4)));
    }
}
