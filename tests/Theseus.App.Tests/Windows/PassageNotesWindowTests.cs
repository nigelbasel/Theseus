using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Theseus.App;
using Theseus.App.Markdown;
using Theseus.App.ViewModels;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using static Theseus.Tests.Windows.DialogHost;

namespace Theseus.Tests.Windows;

/// <summary>
/// Notes on passages, in the report and spec windows: a selection or a heading is noted, the notes go back quoted in the reason, and
/// the next version shows which of the passages still read the same.
/// </summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public class PassageNotesWindowTests
{
    private const string First = "# Report\n\n## Scope\n\nThe **scenarios** are kept.\n\n## Tests\n\nTwelve tests run.\n";
    private const string Next = "# Report\n\n## Scope\n\nThe scenarios are gone.\n\n## Tests\n\nTwelve tests run.\n";

    private readonly List<string> _sent = [];
    private string _folder = string.Empty;
    private PassageNoteBook _book = null!;

    [SetUp]
    public void SetUp()
    {
        _sent.Clear();
        _folder = Directory.CreateTempSubdirectory("theseus-notes").FullName;
        _book = new PassageNoteBook(Path.Combine(_folder, "passage-notes.json"));
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void InTheReportWindow_NotesGoBackQuoted_BelowWhatWasTyped()
    {
        ReportWindow window = Report(First);

        try
        {
            window.Model.WholeCommand.Execute(null);
            Note(window.ReportView, window.Model.Notes, "scenarios are", "Whose?");
            NoteOnHeading(window.ReportView, window.Model.Notes, "Tests", "Too few.");
            window.Model.AskSendBackCommand.Execute(null);
            window.Model.Reason = "Two things.";
            window.Model.SendBackCommand.Execute(null);
        }
        finally
        {
            window.Close();
        }

        string nl = Environment.NewLine;
        Assert.That(_sent.Single(), Is.EqualTo($"Two things.{nl}{nl}> scenarios are{nl}{nl}Whose?{nl}{nl}> Tests{nl}{nl}Too few."));
    }

    [Test]
    public void NotesAlone_AreEnoughToSendBack()
    {
        ReportWindow window = Report(First);

        try
        {
            Assert.That(window.Model.Notes.AddCommand.CanExecute(null), Is.False, "nothing is selected");
            window.Model.WholeCommand.Execute(null);
            Note(window.ReportView, window.Model.Notes, "Twelve tests", "Which?");
            window.Model.AskSendBackCommand.Execute(null);

            Assert.That(window.Model.SendBackCommand.CanExecute(null), Is.True);
        }
        finally
        {
            window.Close();
        }
    }

    [Test]
    public void TheNextReport_MarksEachNotedPassage_AsTheSameOrChanged()
    {
        string first = SpecIdentity.Hash(First);
        _book.Sent("lk-1", first, [new PassageNote("The scenarios are kept.", "Scope", "Whose?"), new PassageNote("Twelve tests run.", "Tests", "Which?")]);
        ReportWindow window = Report(Next);

        try
        {
            window.Model.WholeCommand.Execute(null);
            Pump();

            Assert.That(window.Model.Notes.Earlier.Select(note => note.Standing), Is.EqualTo(new[] { "Changed", "Still reads the same" }));
            DrawnText drawn = new(window.ReportView.Document);
            Assert.That(drawn.Find("Twelve tests run.", "Tests")!.GetPropertyValue(TextElement.BackgroundProperty), Is.InstanceOf<Brush>(), "the passage is marked");
            Assert.That(drawn.HeadingOf("Scope")!.Background, Is.Not.Null, "a passage that is gone is marked at its heading");

            window.Model.SummaryCommand.Execute(null);
            window.Model.Notes.Earlier[1].GoToCommand.Execute(null);

            Assert.That((window.Model.IsWhole, window.ReportView.Selection.Text), Is.EqualTo((true, "Twelve tests run.")));
        }
        finally
        {
            window.Close();
        }
    }

    [Test]
    public void ANoteOnTheSummary_IsLookedForThere_AndShownThere()
    {
        const string Claimed = "4.1.1: Search is fast.";
        _book.Sent("lk-1", SpecIdentity.Hash(First), [new PassageNote(Claimed, "Criteria claimed", "How fast?")]);
        ReportWindow window = Report("Delivers: 4.1.1\n\n" + Next, new ReportedCriterion("4.1", 1, "Search is fast.", "Search"));

        try
        {
            Pump();
            window.Model.WholeCommand.Execute(null);
            window.Model.Notes.Earlier.Single().GoToCommand.Execute(null);

            Assert.That(window.Model.Notes.Earlier.Single().Standing, Is.EqualTo("Still reads the same"));
            Assert.That(window.Model.IsWhole, Is.False);
            Assert.That(window.ReportView.Selection.Text, Does.EndWith(Claimed), "a list item's mark is selected with it");
        }
        finally
        {
            window.Close();
        }
    }

    [Test]
    public void NotesNotSent_AreThereWhenTheWindowOpensAgain()
    {
        ReportWindow window = Report(First);
        window.Model.WholeCommand.Execute(null);
        Note(window.ReportView, window.Model.Notes, "Twelve tests", "Which?");
        window.Close();

        ReportWindow again = Report(First);

        try
        {
            Assert.That(again.Model.Notes.Unsent.Single().Note, Is.EqualTo(new PassageNote("Twelve tests", "Tests", "Which?")));
        }
        finally
        {
            again.Close();
        }
    }

    [Test]
    public void InTheSpecWindow_NotesGoBackQuoted_AndTheNextVersionIsMarkedInTheSameWindow()
    {
        string path = Path.Combine(_folder, "spec.md");
        File.WriteAllText(path, First);
        SpecAtGate spec = new("p", "step", SpecIdentity.Hash(First), First, new WorkstreamSource(_folder));
        SpecWindow window = (SpecWindow)Open(new SpecWindow(new SpecWindowViewModel(spec, shown => shown.ReadAgain(), _ => null, _ => true, _ => { }, (_, reason) =>
        {
            _sent.Add(reason);

            return string.Empty;
        })
        { Notes = new PassageNotesViewModel(_book, "p/step") }));

        try
        {
            Note(window.PreviewView, window.Model.Notes, "The scenarios are kept.", "Whose?");
            window.Model.AskRejectCommand.Execute(null);
            window.Model.RejectCommand.Execute(null);
            File.WriteAllText(path, Next);
            window.Model.Refresh();
            Pump();

            Assert.That(_sent.Single(), Is.EqualTo($"> The scenarios are kept.{Environment.NewLine}{Environment.NewLine}Whose?"));
            Assert.That(window.Model.Notes.Earlier.Single().Standing, Is.EqualTo("Changed"));
        }
        finally
        {
            window.Close();
        }
    }

    private ReportWindow Report(string text, params ReportedCriterion[] criteria)
    {
        ReportWindowViewModel model = new(new ReportToRead("lk-1", "Build", @"C:\work\REPORT.md", null, []) { Summary = read => new ReportSummary(read, criteria, []) },
            _ => null, (_, reason) =>
            {
                _sent.Add(reason);

                return new SendBackOutcome(null, string.Empty);
            }, _ => { })
        { Notes = new PassageNotesViewModel(_book, "lk-1") };
        Task loading = model.LoadAsync(_ => text);

        while (!loading.IsCompleted)
        {
            Pump();
        }

        return (ReportWindow)Open(new ReportWindow(model));
    }

    private static void Note(FlowDocumentScrollViewer viewer, PassageNotesViewModel notes, string passage, string text)
    {
        Pump();
        TextRange found = new DrawnText(viewer.Document).Find(passage, string.Empty)!;
        viewer.Selection.Select(found.Start, found.End);
        notes.AddCommand.Execute(null);
        notes.Unsent[^1].Text = text;
    }

    private static void NoteOnHeading(FlowDocumentScrollViewer viewer, PassageNotesViewModel notes, string heading, string text)
    {
        Paragraph at = new DrawnText(viewer.Document).HeadingOf(heading)!;
        viewer.Selection.Select(at.ContentStart, at.ContentEnd);
        notes.AddCommand.Execute(null);
        notes.Unsent[^1].Text = text;
    }
}
