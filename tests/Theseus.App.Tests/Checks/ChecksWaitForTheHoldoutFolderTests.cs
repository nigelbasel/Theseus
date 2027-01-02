using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Worktrees;

namespace Theseus.Tests.Checks;

/// <summary>
/// A Tests card given no holdout folder is told there are no hidden scenarios, so none is made while the folder is found
/// but not in use yet.
/// </summary>
[TestFixture]
public class ChecksWaitForTheHoldoutFolderTests
{
    private const string NotYet = "the folder is not listed yet";
    private const string Holdout = @"C:\holdout";

    private string _records = null!;
    private volatile string? _why;
    private Cards _cards = null!;
    private Log _log = null!;

    [SetUp]
    public void SetUp()
    {
        _records = Directory.CreateTempSubdirectory("theseus-holdout-wait-").FullName;
        _why = NotYet;
        _cards = new Cards();
        _log = new Log();
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_records, recursive: true);

    [Test]
    public void APass_StartsOnceTheFolderIsListed_WithTheFolder()
    {
        Task asked = Checks(TimeSpan.FromMinutes(1)).Asked("builder", onlyIfNeverChecked: false);

        Assert.That(asked.Wait(TimeSpan.FromMilliseconds(500)), Is.False);
        Assert.That(_cards.Reach, Is.Empty, "no Tests card is made without it");

        _why = null;

        Assert.That(asked.Wait(TimeSpan.FromSeconds(20)), Is.True);
        Assert.That(_cards.Reach.Single(), Is.EqualTo(new[] { Holdout }));
    }

    [Test]
    public void AFolderThatIsNeverListed_StartsNoPass_AndSaysWhy()
    {
        Checks(TimeSpan.Zero).Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.That(_cards.Reach, Is.Empty);
        Assert.That(_log.Said, Is.EqualTo(new[] { $"not started: {NotYet}" }));
    }

    private StepChecks Checks(TimeSpan patience) => new(
        _ => new CheckStepFacts("builder", "Login", "login", _records, "owner/primary", string.Empty, DateTimeOffset.UnixEpoch), _ => null,
        _ => _why is null ? Holdout : string.Empty, new StepCheckRecordBook(), _cards, _ => @"C:\work\login\app", new NoScratch(), _log, new AtOnce(),
        new RefreshBatch(() => { }), () => "The coding rules.")
    {
        HoldoutWaitOf = _ => _why,
        HoldoutPatience = patience,
    };

    private sealed class Cards : ICheckCards
    {
        public List<IReadOnlyList<string>> Reach { get; } = [];

        public string CardFor(CheckStepFacts step, WorkstreamRole role, IReadOnlyList<string> reach, string brief)
        {
            if (role == WorkstreamRole.Tester)
            {
                Reach.Add(reach);
            }

            return role.ToString();
        }

        public bool IsRunning(string key) => false;

        public string? Start(string key, string brief) => null;

        public bool Tell(string builder, string text, bool start) => true;

        public bool TellLead(string builder, string text) => true;

        public string? LeadOf(string builder) => null;

        public void Pause(string builder, string reason)
        {
        }

        public void LiftPause(string builder)
        {
        }
    }

    private sealed class NoScratch : IScratchWorktrees
    {
        public string FolderOf(string builder) => @"C:\scratch";

        public bool Exists(string builder) => false;

        public string? Make(string builder, string code) => null;

        public void Remove(string builder)
        {
        }

        public void RemoveAllBut(Func<string, bool> keep)
        {
        }
    }

    private sealed class AtOnce : IWindowThread
    {
        public Task<T> Run<T>(Func<T> work) => Task.FromResult(work());
    }

    private sealed class Log : ICheckLog
    {
        public List<string> Said { get; } = [];

        public void Did(string builder, string what) => Said.Add(what);

        public void Failed(string builder, Exception exception) => Said.Add(exception.ToString());
    }
}
