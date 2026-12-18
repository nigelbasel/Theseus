using Theseus.App.ViewModels;
using Theseus.Model.Questions;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// A question asked with ask_owner shows, with a button per answer, however the card is held: a held card's session still
/// refuses instructions while it waits for the answer, so a question hidden while it is held blocks it unseen.
/// </summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[NonParallelizable]
public sealed class HeldCardQuestionsTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private const string Session = "a1b2c3d4-0000-4000-8000-000000000038";
    private ShellFixture _fixture = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(Nine);
        _fixture.Card("reshape", lastSessionId: Session);
        _fixture.Settings.Write(_fixture.Settings.Read() with { CardsStoppedByOwner = ["reshape"] });
        _fixture.Stores.Questions.Ask(new OwnerQuestion(Session, "Reshape objective 4 now?", IsGuess: false, Nine) { Options = ["Yes", "Not yet"] });
        _fixture.Shell.Refresh();
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void AHeldCardsOpenQuestion_ShowsInWaitingForYou_WithAButtonPerAnswer()
    {
        WaitingQuestionRow row = Waiting().Questions.Single();

        Assert.Multiple(() =>
        {
            Assert.That(_fixture.Shell.Board.Card("reshape")!.WaitsHeld, Is.True, "the card is held");
            Assert.That(row.Key, Is.EqualTo("reshape"));
            Assert.That(row.Answers.Select(answer => answer.Label), Is.EqualTo(new[] { "Answer: Yes", "Answer: Not yet", "Answer in my own words…" }));
        });
    }

    [Test]
    public void AnsweringIt_ClosesTheQuestion_SoNothingIsLeftWaitingOnTheOwner()
    {
        WaitingQuestionRow row = Waiting().Questions.Single();

        row.Answers.Single(answer => answer.Label == "Answer: Yes").Command.Execute(null);
        _fixture.Shell.Refresh();

        Assert.Multiple(() =>
        {
            Assert.That(_fixture.Stores.Questions.Read(Session), Is.Not.Null.And.Property(nameof(OwnerQuestion.IsOpen)).False);
            Assert.That(_fixture.Stores.Questions.Read(Session)!.Answer, Is.EqualTo("Yes"));
            Assert.That(Waiting().Questions, Is.Empty, "an answered question no longer waits");
        });
    }

    private WaitingForYouViewModel Waiting()
    {
        WaitingForYouViewModel waiting = new()
        {
            Actions = new WaitingQuestionActions((key, answer) => _fixture.Shell.AnswerQuestion(key, answer), _ => { }, _ => { }, _ => { }),
        };
        waiting.Show(_fixture.Shell.Board.Cards, []);

        return waiting;
    }
}
