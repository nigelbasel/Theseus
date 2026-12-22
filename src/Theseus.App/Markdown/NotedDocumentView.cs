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
    private readonly Action<FlowDocument>? _showPart;
    private IReadOnlyList<FlowDocument> _parts = [];
    private TextSelection? _followed;

    /// <summary>Joins them.</summary>
    /// <param name="viewer">What draws the document.</param>
    /// <param name="notes">The notes beside it.</param>
    /// <param name="showPart">Shows one of the parts marked, where the viewer shows them one at a time, or null.</param>
    public NotedDocumentView(FlowDocumentScrollViewer viewer, PassageNotesViewModel notes, Action<FlowDocument>? showPart = null)
    {
        _showPart = showPart;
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

    /// <summary>Marks the passages an earlier version was sent back for, and says which still read the same.</summary>
    /// <param name="parts">The document as it is drawn, in one part or more; the one a note is looked for in first comes first.</param>
    // Every place is found before any is marked, since a mark splits the runs the places are counted in.
    public void Mark(params FlowDocument[] parts)
    {
        _parts = parts;
        List<DrawnText> drawn = [.. parts.Select(part => new DrawnText(part))];
        List<(EarlierNoteViewModel Note, List<TextRange> Places)> found =
            [.. _notes.Earlier.Select(note => (note, drawn.Select(part => part.Find(note.Note.Passage, note.Note.Heading)).OfType<TextRange>().ToList()))];

        foreach ((EarlierNoteViewModel note, List<TextRange> places) in found)
        {
            note.IsStillThere = places.Count > 0;

            foreach (TextRange place in places)
            {
                place.ApplyPropertyValue(TextElement.BackgroundProperty, Brush("SystemFillColorAttentionBackgroundBrush"));
            }

            foreach (Paragraph heading in places.Count > 0 ? [] : drawn.Select(part => part.HeadingOf(note.Note.Heading)).OfType<Paragraph>())
            {
                heading.SetResourceReference(TextElement.BackgroundProperty, "SystemFillColorCautionBackgroundBrush");
            }
        }
    }

    private Brush? Brush(string key) => _viewer.TryFindResource(key) as Brush;

    private void GoTo(PassageNote note)
    {
        if ((_parts.FirstOrDefault(part => new DrawnText(part).Find(note.Passage, note.Heading) is not null)
             ?? _parts.FirstOrDefault(part => new DrawnText(part).HeadingOf(note.Heading) is not null)) is { } holding)
        {
            _showPart?.Invoke(holding);
        }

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
