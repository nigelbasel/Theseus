using Theseus.App.ViewModels;
using Theseus.Model.Links;

namespace Theseus.Tests.ViewModels;

/// <summary>Ask for the report starts the card that ended without one, wherever the board has put it, with that one instruction.</summary>
[TestFixture]
public class AskForReportTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
    private static readonly Link Owed = new("lk-1", LinkKind.ReportsBack, "spike", "lead", Nine, "board", Output: @"C:\work\REPORT.md");

    private ShellFixture _fixture = null!;

    private ShellViewModel Shell => _fixture.Shell;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(Nine);
        _fixture.Card("spike", lastSessionId: "11111111-2222-3333-4444-555555555555");
        Shell.Reconcile.Run();
        _fixture.Dispatcher.RunAll();
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void ACardThatEnded_IsStarted_ToWriteItsReport()
    {
        string? refusal = new AskForReport(Shell).Of(Owed);

        Assert.That((refusal, _fixture.Runs.Count), Is.EqualTo(((string?)null, 1)), Shell.Notice);
        Assert.That(Shell.Notice, Is.EqualTo("Card spike is started again, to write its report and hand it in."));
    }

    [Test]
    public void AnArchivedCard_IsBroughtBackFirst()
    {
        Shell.Board.SetArchived(Shell.Board.Card("spike")!, true);
        Assert.That(Shell.Board.Card("spike"), Is.Null);

        string? refusal = new AskForReport(Shell).Of(Owed);

        Assert.That((refusal, _fixture.Runs.Count, Shell.Board.Card("spike")?.IsArchived), Is.EqualTo(((string?)null, 1, (bool?)false)), Shell.Notice);
    }

    [Test]
    public void ACardInDone_IsMovedOutOfIt()
    {
        WorkstreamCardViewModel card = Shell.Board.Card("spike")!;
        Shell.Board.Place("spike", Shell.Board.Stages[^1], card.Area);
        Assert.That(Shell.Board.Card("spike")!.Column, Is.EqualTo(Shell.Board.Stages[^1]));

        string? refusal = new AskForReport(Shell).Of(Owed);

        Assert.That((refusal, _fixture.Runs.Count, Shell.Board.Card("spike")!.Column == Shell.Board.Stages[^1]), Is.EqualTo(((string?)null, 1, false)), Shell.Notice);
    }

    [Test]
    public void ACardNoLongerThere_SaysSo()
    {
        Assert.That(new AskForReport(Shell).Of(Owed with { From = "gone" }), Is.EqualTo("gone is not on the board, so nobody can be asked."));
    }
}
