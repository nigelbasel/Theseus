using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// Amber means "you can act on this now" (1.6b point 3c, Nigel 2026-11-27: "the amber banner above the project has a number
/// of items with no actions ... I can't do anything about them, so they are just noise"): every item in the band, an
/// objective's box or the no-piece box carries an answer that does something, and what asks nothing is said elsewhere.
/// </summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public class AmberItemsHaveActionsTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private TestProjectsFolder _folder = null!;
    private ProjectViews _views = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = TestProjectsFolder.Create();
        _views = new ProjectViews(_folder);
    }

    [TearDown]
    public void TearDown() => _folder.Dispose();

    private IEnumerable<ProjectViewModel> Views()
    {
        yield return _views.Large();
        yield return _views.Theseus();
        yield return _views.BuildYourMarket();
        yield return _views.BuildYourMarket(otherWaits: _ =>
        [
            new WaitItem(WaitKind.ConfirmReport, "A check reported.", []),
            new WaitItem(WaitKind.ChecksStuck, "No folder.", ["a-piece-with-no-box"]),
            new WaitItem(WaitKind.ResetBreaker, "Paused.", []) { CardKey = "writer", Since = DateTimeOffset.UnixEpoch },
        ]);
    }

    [Test]
    public void EveryAmberItem_HasAnAnswerThatDoesSomething()
    {
        foreach (ProjectViewModel view in Views())
        {
            IEnumerable<WaitItemViewModel> amber =
            [
                .. view.Waits, .. view.NoPieceWaits, .. view.AllObjectives.SelectMany(objective => objective.Waits),
            ];

            Assert.That(amber, Has.All.Matches<WaitItemViewModel>(line => line.Answers.Count > 0 && line.Answers.All(answer => answer.Command.CanExecute(null))),
                view.Title);
        }
    }

    [Test]
    public void AWaitWhoseAnswersCannotBeCarriedOut_OffersItsWork_SoTheBoardAndTheBandAgree()
    {
        string? named = null;
        ProjectViewModel view = _views.BuildYourMarket(otherWaits: pieces =>
        {
            named = pieces.First(piece => piece.IsCurrentPiece).Name;

            return [new WaitItem(WaitKind.ChecksStuck, "The check cannot run.", [named]) { Subject = "A build" }];
        });
        WaitItemViewModel line = view.Waits.Single(wait => wait.Item.Kind == WaitKind.ChecksStuck);

        Assert.That(line.Answers.Select(answer => answer.Label), Is.EqualTo(new[] { "Show its work" }));
        Assert.That(view.Waits, Has.Count.EqualTo(view.Overview.Waits.Count), "the band counts what the board and the sentence count");
    }

    [Test]
    public void LetItRunAgain_OnChecksThatDidNotSettle_LiftsThePause_AndLeavesTheNextPassToTheBuilder()
    {
        string folder = Directory.CreateTempSubdirectory("theseus-let-it-run-").FullName;

        try
        {
            StepCheckRecordBook books = new StepCheckRecordBook();
            StepCheckRecords records = books.Of(folder);

            for (int pass = 1; pass <= CheckHistory.PassLimit; pass++)
            {
                records.Begin();
                records.Review(new ReviewHalf("review", "abc1234", [new CheckFinding($"{pass}.1", FindingKind.Naming, "Rename it.")], [], "", Nine));
                records.Tests(new TestsHalf("tests", "abc1234", 10, 0, string.Empty, [], Nine));
            }

            List<string> asked = [];
            CheckStepFacts step = new("a-build", "A build", "a-build", folder, "nigel/theseus", string.Empty, Nine);
            ProjectCommands actions = _views.Actions with
            {
                StalledChecks = new StalledChecks(asked.Add, _ => null, _ => step, books, _ => null, new SaidChecks(), () => { }),
            };
            ProjectViewModel view = _views.BuildYourMarket(actions: actions, otherWaits: pieces =>
                [new WaitItem(WaitKind.ChecksStuck, "Did not settle.", [pieces.First(piece => piece.IsCurrentPiece).Name]) { Subject = "A build", CardKey = "a-build" }]);

            view.Waits.Single(wait => wait.Item.Kind == WaitKind.ChecksStuck).Answers.Single(answer => answer.Label == "Let it run again").Command.Execute(null);

            Assert.Multiple(() =>
            {
                Assert.That(_views.Ran, Is.EqualTo(new[] { "UnpauseAndStart:a-build" }));
                Assert.That(records.Read().HasGivenUp, Is.False, "the step no longer waits on the owner while the builder fixes");
                Assert.That(asked, Is.Empty, "no pass starts until the builder asks for one");
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private sealed class SaidChecks : ICheckLog
    {
        public void Did(string builder, string what)
        {
        }

        public void Failed(string builder, Exception exception)
        {
        }
    }

    [Test]
    public void AWaitNothingCanAnswer_IsNotShown_AndTheBandCountsOnlyWhatItShows()
    {
        ProjectViewModel view = _views.BuildYourMarket(otherWaits: _ => [new WaitItem(WaitKind.ConfirmReport, "A check reported.", [])]);

        Assert.That(view.Waits.Select(line => line.Item.Kind), Has.No.Member(WaitKind.ConfirmReport), "a report with no card cannot be opened");
        Assert.That(view.WaitsHeading, Is.EqualTo($"◆ Waits for you ({view.Waits.Count})"));
    }

    [Test]
    public void AnAnswerOnItsWay_IsSaidUnderTheBand_NotInIt()
    {
        ProjectViewModel view = _views.BuildYourMarket(underway: ["Checking one build…"]);

        Assert.That(view.Waits.Select(line => line.Item.Kind), Has.No.Member(WaitKind.Delivering));
        Assert.That(view.UnderwayText, Does.Contain("Checking one build"));
    }
}
