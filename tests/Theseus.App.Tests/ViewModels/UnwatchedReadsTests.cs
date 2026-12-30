using Theseus.App.ViewModels;

namespace Theseus.Tests.ViewModels;

/// <summary>Background work nobody waits for says when it fails.</summary>
[TestFixture]
public class UnwatchedReadsTests
{
    private readonly List<string> _said = [];

    [Test]
    public async Task WorkThatFails_SaysWhatFailed_AndWhy()
    {
        await new UnwatchedReads((_, work) => Task.Run(work), (said, _) => _said.Add(said)).Run("Reading what Card one has done…", () => throw new IOException("the disk is full"));

        Assert.That(_said, Is.EqualTo(new[] { "Reading what Card one has done failed: the disk is full" }));
    }

    [Test]
    public async Task WorkThatSucceeds_SaysNothing()
    {
        await new UnwatchedReads(async (_, work) => (await Task.Run(work))(), (said, _) => _said.Add(said)).Run("Reading…", () => () => { });

        Assert.That(_said, Is.Empty);
    }

    [SetUp]
    public void Forget() => _said.Clear();
}
