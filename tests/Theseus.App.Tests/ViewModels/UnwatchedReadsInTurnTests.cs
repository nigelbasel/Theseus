using Theseus.App.ViewModels;

namespace Theseus.Tests.ViewModels;

/// <summary>Two pieces of background work where the second acts on what the first read.</summary>
[TestFixture]
public class UnwatchedReadsInTurnTests
{
    private List<string> _did = null!;
    private UnwatchedReads _reads = null!;

    [SetUp]
    public void SetUp()
    {
        _did = [];
        _reads = new UnwatchedReads((_, work) =>
        {
            work()();

            return Task.CompletedTask;
        }, (told, _) => _did.Add(told));
    }

    [Test]
    public async Task TheNext_IsMadeOnceTheFirstHasLanded()
    {
        await _reads.Run("Reading the sessions…", () => () => _did.Add("landed"), () =>
        {
            _did.Add("made");

            return () => () => _did.Add("closed");
        });

        Assert.That(_did, Is.EqualTo(new[] { "landed", "made", "closed" }));
    }

    [Test]
    public async Task WhenTheFirstFails_TheFailureIsTold_AndTheNextIsNeverMade()
    {
        await _reads.Run("Reading the sessions…", () => throw new UnauthorizedAccessException("no access"), () =>
        {
            _did.Add("made");

            return () => () => _did.Add("closed");
        });

        Assert.That(_did, Is.EqualTo(new[] { "Reading the sessions failed: no access" }));
    }
}
