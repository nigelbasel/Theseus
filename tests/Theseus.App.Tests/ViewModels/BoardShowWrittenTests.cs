namespace Theseus.Tests.ViewModels;

[TestFixture]
public class BoardShowWrittenTests
{
    [Test]
    public void ShowWritten_PutsTheNewCardOnTheBoardAtOnce_WithoutReadingTheOtherPlansAgain()
    {
        BoardFixture fixture = new BoardFixture().With("one");
        fixture.Board.Refresh();
        string shown = fixture.Card("one")!.Title;
        fixture.Retitle("one", "Retitled since").With("two");

        fixture.Board.ShowWritten("two");

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Card("two"), Is.Not.Null, "the command that wrote it reads its card next");
            Assert.That(fixture.Card("one")!.Title, Is.EqualTo(shown), "every other plan is read in the background, not here");
        });
    }

    [Test]
    public void ShowWritten_AsksForTheRestOfTheBoardToBeReadAgain()
    {
        BoardFixture fixture = new BoardFixture().With("one");
        int asked = 0;
        fixture.Board.RefreshRest = () => asked++;

        fixture.Board.ShowWritten("one");

        Assert.That(asked, Is.EqualTo(1));
    }
}
