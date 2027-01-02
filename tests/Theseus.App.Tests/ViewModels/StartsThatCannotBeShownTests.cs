using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Domain;

namespace Theseus.Tests.ViewModels;

/// <summary>A start whose outcome cannot be applied still ends, so whoever asked for it is answered.</summary>
[TestFixture]
public class StartsThatCannotBeShownTests
{
    [Test]
    public void AnOutcomeThatCannotBeApplied_IsTold_AndTheRestStillOpen_AndThePressEnds()
    {
        List<string> failed = [];
        List<string> opened = [];
        bool isFinished = false;
        CardStarts starts = new(new BusyLineViewModel())
        {
            OffThread = (_, _) => Task.FromResult(new LaunchOutcome("a-session", null, null)),
            Failed = (failure, cards) => failed.Add($"{cards}: {failure.Message}"),
        };

        starts.Run([Start("first"), Start("second")], _ => { }, (start, _) =>
        {
            opened.Add(start.Workstream.Key);

            if (opened.Count == 1)
            {
                throw new InvalidOperationException("no such card");
            }
        }, () => isFinished = true);

        Assert.Multiple(() =>
        {
            Assert.That(opened, Is.EqualTo(new[] { "first", "second" }));
            Assert.That(failed, Is.EqualTo(new[] { "first: no such card" }));
            Assert.That((isFinished, starts.IsStarting("second")), Is.EqualTo((true, false)));
        });
    }

    private static CardStart Start(string key) => new(new Workstream(key, key, "#208DD7", false, @"C:\work\" + key, [], "Carry on.", 0, "New",
        false, false, false, null, [], null, DateTimeOffset.UnixEpoch), null, _ => new LaunchOutcome(key, null, null));
}
