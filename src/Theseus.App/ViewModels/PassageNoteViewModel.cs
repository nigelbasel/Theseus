using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>A note not sent yet: the passage it is about, and what the user says, to be changed until it is sent.</summary>
public sealed class PassageNoteViewModel : ObservableObject
{
    private readonly PassageNote _made;
    private string _text;

    /// <summary>Creates the note's row.</summary>
    /// <param name="note">The note.</param>
    /// <param name="goTo">Shows its passage in the document.</param>
    /// <param name="remove">Takes the note away.</param>
    public PassageNoteViewModel(PassageNote note, Action<PassageNote> goTo, Action<PassageNoteViewModel> remove)
    {
        _made = note ?? throw new ArgumentNullException(nameof(note));
        _text = note.Text;
        GoToCommand = new Command(_ => goTo(Note));
        RemoveCommand = new Command(_ => remove(this));
    }

    /// <summary>The note as it stands.</summary>
    public PassageNote Note => _made with { Text = _text };

    /// <summary>The passage it is about.</summary>
    public string Passage => _made.Passage;

    /// <summary>What the user says.</summary>
    public string Text
    {
        get => _text;
        set => Set(ref _text, value ?? string.Empty);
    }

    /// <summary>Shows its passage in the document.</summary>
    public Command GoToCommand { get; }

    /// <summary>Takes the note away.</summary>
    public Command RemoveCommand { get; }
}
