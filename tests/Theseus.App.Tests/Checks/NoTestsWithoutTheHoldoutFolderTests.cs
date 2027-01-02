using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Worktrees;

namespace Theseus.Tests.Checks;

/// <summary>
/// A Tests card given no holdout folder is told there are no hidden scenarios, so none is started while the folder is
/// found but not in use yet.
/// </summary>
[TestFixture]
public class NoTestsWithoutTheHoldoutFolderTests
{
    private const string NotYet = "the folder is not listed yet";
    private const string Holdout = @"C:\holdout";

    private string _records = null!;
    private string? _why;
    private StepCheckRecordBook _book = null!;
    private Cards _cards = null!;

    [SetUp]
    public void SetUp()
    {
        _records = Directory.CreateTempSubdirectory("theseus-holdout-wait-").FullName;
        _why = NotYet;
        _book = new StepCheckRecordBook();
        _cards = new Cards();
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_records, recursive: true);

    [Test]
    public void AFolderNotInUseYet_StartsTheReviewButNoTests_AndThePassSaysWhy()
    {
        Checks().Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.That(_cards.Started, Is.EqualTo(new[] { nameof(WorkstreamRole.Reviewer) }));
        Assert.That(_book.Of(_records).Read().StalledBecause, Is.EqualTo($"its tests card was not started: {NotYet}"));
    }

    [Test]
    public void StartedAgainOnceTheFolderIsInUse_ItsTestsAreGivenIt()
    {
        StepChecks checks = Checks();
        checks.Asked("builder", onlyIfNeverChecked: false).Wait();
        _why = null;

        checks.Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.That(_cards.Started, Does.Contain(nameof(WorkstreamRole.Tester)));
        Assert.That(_cards.TestersReach, Is.EqualTo(new[] { Holdout }));
        Assert.That(_book.Of(_records).Read().StalledBecause, Is.Null);
    }

    private StepChecks Checks() => new(
        _ => new CheckStepFacts("builder", "Login", "login", _records, "owner/primary", string.Empty, DateTimeOffset.UnixEpoch), _ => null,
        _ => _why is null ? Holdout : string.Empty, _book, _cards, _ => @"C:\work\login\app", new NoScratch(), new Log(), new AtOnce(),
        new RefreshBatch(() => { }), () => "The coding rules.")
    {
        NoHoldoutBecauseOf = _ => _why,
    };

    private sealed class Cards : ICheckCards
    {
        public List<string> Started { get; } = [];

        public IReadOnlyList<string> TestersReach { get; private set; } = [];

        public string CardFor(CheckStepFacts step, WorkstreamRole role, IReadOnlyList<string> reach, string brief)
        {
            if (role == WorkstreamRole.Tester)
            {
                TestersReach = reach;
            }

            return role.ToString();
        }

        public bool IsRunning(string key) => false;

        public string? Start(string key, string brief)
        {
            Started.Add(key);

            return null;
        }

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
        public void Did(string builder, string what)
        {
        }

        public void Failed(string builder, Exception exception)
        {
        }
    }
}
