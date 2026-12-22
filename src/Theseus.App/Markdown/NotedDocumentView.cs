using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Theseus.App.ViewModels;
using Theseus.Model.Projects;

namespace Theseus.App.Markdown;

/// <summary>
/// Joins a drawn document to the notes beside it: what is selected can be noted, from the button or the right-click menu, a note
/// goes to its place, and the passages an earlier version was sent back for are marked.
/// </summary>
public sealed class NotedDocumentView
{
    private readonly FlowDocumentScrollViewer _viewer;
    private readonly PassageNotesViewModel _notes;
    private readonly Action? _showWhole;
    private TextSelection? _followed;

    /// <summary>Joins them.</summary>
    /// <param name="viewer">What draws the document.</param>
    /// <param name="notes">The notes beside it.</param>
    /// <param name="showWhole">Shows the whole document where the viewer may be showing a part, or null.</param>
    public NotedDocumentView(FlowDocumentScrollViewer viewer, PassageNotesViewModel notes, Action? showWhole = null)
    {
        _showWhole = showWhole;
        _viewer = viewer ?? throw new ArgumentNullException(nameof(viewer));
        _notes = notes ?? throw new ArgumentNullException(nameof(notes));
        _notes.GoTo += GoTo;
        _viewer.ContextMenu = new ContextMenu
        {
            Items =
            {
                new MenuItem { Header = "Add a no_te", Command = notes.AddCommand },
                new Separator(),
                new MenuItem { Command = ApplicationCommands.Copy, CommandTarget = viewer },
                new MenuItem { Command = ApplicationCommands.SelectAll, CommandTarget = viewer },
            },
        };
        _viewer.ContextMenuOpening += (_, e) => SelectParagraphOf(e.OriginalSource as DependencyObject);
    }

    /// <summary>Shows a drawn document, and follows what is selected in it.</summary>
    public void Show(FlowDocument document)
    {
        _viewer.Document = document;
        _notes.Selected = null;
        Follow();
        _viewer.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, Follow);
    }

    private void Follow()
    {
        if (_viewer.Selection is { } selection && !ReferenceEquals(selection, _followed))
        {
            _followed = selection;
            selection.Changed += (_, _) => Select();
        }
    }

    private void Select() => _notes.Selected = _viewer is { Selection: { IsEmpty: false } selection, Document: { } document }
        ? new DrawnText(document) is var drawn ? new PassageAt(drawn.Between(selection.Start, selection.End), drawn.HeadingAt(selection.Start)) : null
        : null;

    /// <summary>Marks, in the whole document, the passages an earlier version was sent back for, and says which still read the same.</summary>
    // Every place is found before any is marked, since a mark splits the runs the places are counted in.
    public void Mark(FlowDocument document)
    {
        DrawnText drawn = new(document);
        List<(EarlierNoteViewModel Note, TextRange? Place)> places = [.. _notes.Earlier.Select(note => (note, drawn.Find(note.Note.Passage, note.Note.Heading)))];

        foreach ((EarlierNoteViewModel note, TextRange? place) in places)
        {
            note.IsStillThere = place is not null;

            if (place is not null)
            {
                place.ApplyPropertyValue(TextElement.BackgroundProperty, Brush("SystemFillColorAttentionBackgroundBrush"));
            }
            else if (drawn.HeadingOf(note.Note.Heading) is { } heading)
            {
                heading.SetResourceReference(TextElement.BackgroundProperty, "SystemFillColorCautionBackgroundBrush");
            }
        }
    }

    private Brush? Brush(string key) => _viewer.TryFindResource(key) as Brush;

    private void GoTo(PassageNote note)
    {
        _showWhole?.Invoke();

        if (_viewer.Document is not { } document)
        {
            return;
        }

        DrawnText drawn = new(document);

        if (drawn.Find(note.Passage, note.Heading) is { } place)
        {
            _viewer.Selection?.Select(place.Start, place.End);
            (place.Start.Parent as FrameworkContentElement)?.BringIntoView();
        }
        else
        {
            drawn.HeadingOf(note.Heading)?.BringIntoView();
        }
    }

    private void SelectParagraphOf(DependencyObject? pressed)
    {
        if (_viewer.Selection is not { IsEmpty: true } selection)
        {
            return;
        }

        DependencyObject? at = pressed;

        while (at is not null and not Paragraph)
        {
            at = (at as FrameworkContentElement)?.Parent;
        }

        if (at is Paragraph paragraph)
        {
            selection.Select(paragraph.ContentStart, paragraph.ContentEnd);
        }
    }
}
