using System.Collections.ObjectModel;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>
/// The user's notes beside a document: those they are making on the version shown, kept until it is sent back or replaced, and
/// those an earlier version went back with, each marked by whether its passage changed.
/// </summary>
public sealed class PassageNotesViewModel : ObservableObject
{
    private readonly PassageNoteBook? _book;
    private readonly string _document;
    private string _version = string.Empty;
    private PassageAt? _selected;
    private bool _isOpen = true;

    /// <summary>Creates the notes of one document.</summary>
    /// <param name="book">Where they are kept, or null to keep them only while the window is open.</param>
    /// <param name="document">The document, as the book names it.</param>
    public PassageNotesViewModel(PassageNoteBook? book, string document)
    {
        _book = book;
        _document = document;
        AddCommand = new Command(_ => Add(), _ => _isOpen && _selected is not null, this);
    }

    /// <summary>The notes not sent yet.</summary>
    public ObservableCollection<PassageNoteViewModel> Unsent { get; } = [];

    /// <summary>The notes an earlier version went back with.</summary>
    public ObservableCollection<EarlierNoteViewModel> Earlier { get; } = [];

    /// <summary>The notes not sent yet, as they stand.</summary>
    public IReadOnlyList<PassageNote> Made => [.. Unsent.Select(note => note.Note)];

    /// <summary>Whether there is any note to show beside the document.</summary>
    public bool HasAny => Unsent.Count > 0 || Earlier.Count > 0;

    /// <summary>Whether an earlier version's notes are shown.</summary>
    public bool HasEarlier => Earlier.Count > 0;

    /// <summary>What is selected in the document, or null.</summary>
    public PassageAt? Selected
    {
        get => _selected;
        set => Set(ref _selected, string.IsNullOrWhiteSpace(value?.Words) ? null : value);
    }

    /// <summary>Adds a note on what is selected.</summary>
    public Command AddCommand { get; }

    /// <summary>Raised to show a note's place in the document.</summary>
    public event Action<PassageNote>? GoTo;

    /// <summary>Raised when a note was added, to be typed in.</summary>
    public event Action<PassageNoteViewModel>? Added;

    /// <summary>Shows the notes of a version of the document, in place of those of the version it replaces.</summary>
    /// <param name="text">The version's text.</param>
    /// <param name="isOpen">Whether the user can still decide it, so notes can be made.</param>
    public void Show(string text, bool isOpen)
    {
        _isOpen = isOpen;
        Selected = null;
        _version = SpecIdentity.Hash(text);
        Unsent.Clear();
        Earlier.Clear();

        foreach (PassageNote note in isOpen ? _book?.Unsent(_document, _version) ?? [] : [])
        {
            Unsent.Add(Row(note));
        }

        foreach (PassageNote note in _book?.SentOnEarlier(_document, _version) ?? [])
        {
            Earlier.Add(new EarlierNoteViewModel(note, each => GoTo?.Invoke(each)));
        }

        Counted();
    }

    /// <summary>Keeps the notes not sent yet, for the next time the document is opened.</summary>
    public void Keep()
    {
        if (_isOpen && _version.Length > 0)
        {
            _book?.Keep(_document, _version, Made);
        }
    }

    /// <summary>The document went back with the notes.</summary>
    public void Sent()
    {
        _book?.Sent(_document, _version, Made);
        Close();
    }

    /// <summary>The document was accepted.</summary>
    public void Accepted()
    {
        _book?.Accepted(_document);
        Close();
    }

    private void Close()
    {
        _isOpen = false;
        Unsent.Clear();
        Counted();
    }

    private void Add()
    {
        if (_selected is not { } selected)
        {
            return;
        }

        PassageNoteViewModel row = Row(new PassageNote(selected.Words, selected.Heading, string.Empty));
        Unsent.Add(row);
        Counted();
        Keep();
        Added?.Invoke(row);
    }

    private PassageNoteViewModel Row(PassageNote note) => new(note, each => GoTo?.Invoke(each), row =>
    {
        Unsent.Remove(row);
        Counted();
        Keep();
    });

    private void Counted()
    {
        Raise(nameof(HasAny));
        Raise(nameof(HasEarlier));
        Raise(nameof(Made));
    }
}
