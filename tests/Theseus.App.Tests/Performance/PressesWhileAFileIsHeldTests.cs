using System.Diagnostics;
using System.Windows.Input;

namespace Theseus.Tests.Performance;

/// <summary>
/// A press whose change is saved gives the window back while another program holds the file, and the change is in the file
/// once it is let go.
/// </summary>
[TestFixture]
[NonParallelizable]
[Apartment(ApartmentState.STA)]
public class PressesWhileAFileIsHeldTests
{
    private const int Presses = 3;

    // Well over what a press takes, and well under how long a save on the window's thread waits for a file held.
    private static readonly TimeSpan MostAPressTakes = TimeSpan.FromMilliseconds(100);

    private PressedBoard _board = null!;

    [OneTimeSetUp]
    public void Build() => _board = new PressedBoard(SyntheticDataFolder.CreateSmallWithCardsAside);

    [OneTimeTearDown]
    public void Finish() => _board.Dispose();

    [TestCase("PieceNodeViewModel.OpenLaterReport", "reports-opened.json")]
    [TestCase("SpecWindowViewModel.AcceptCommand", "spec-acceptances.json")]
    [TestCase("SpecWindowViewModel.AcceptCommand", "accepted-spec-texts.json")]
    [TestCase("SpecWindowViewModel.AcceptCommand", "reported-acceptances.json")]
    [TestCase("SpecWindowViewModel.AcceptCommand", "owner-events.jsonl")]
    [TestCase("ReportWindowViewModel.SendBackCommand", "sent-back.json")]
    [TestCase("ReportWindowViewModel.SendBackCommand", "sent-back.history.jsonl")]
    [TestCase("PassageNotesViewModel.AddCommand", "passage-notes.json")]
    [TestCase("DutiesViewModel.PauseCommand", "duties.json")]
    [TestCase("DutiesViewModel.PauseCommand", "card-events.jsonl")]
    [TestCase("SnapshotsViewModel.RestoreCommand", "restore-pending.txt")]
    public void APress_GivesTheWindowBack_AndItsChangeIsSavedOnceTheFileIsFree(string press, string file)
    {
        List<TimeSpan> took = [];

        while (took.Count < Presses && !took.Any(each => each < MostAPressTakes))
        {
            if (took.Count > 0)
            {
                _board.MakeAgain();
            }

            took.Add(PressedWhileHeld(press, file));
        }

        Assert.That(took.Min(), Is.LessThan(MostAPressTakes), string.Join("; ", took.Select(each => $"{each.TotalMilliseconds:0} ms")));
    }

    private TimeSpan PressedWhileHeld(string press, string file)
    {
        (ICommand command, object? parameter) = _board.Ready(press);
        _board.Shell.Settle();
        string path = Path.Combine(_board.Shell.Fixture.Folders.Data, file);
        TimeSpan took;
        string before;

        using (FileStream held = new(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            before = new StreamReader(held).ReadToEnd();
            Stopwatch pressed = Stopwatch.StartNew();
            _board.Shell.Window.Run(() => command.Execute(parameter));
            took = pressed.Elapsed;
        }

        _board.Shell.SettleAfterPress();

        Assert.That(File.ReadAllText(path), Is.Not.EqualTo(before), $"what {press} changed is in {file}");

        return took;
    }
}
