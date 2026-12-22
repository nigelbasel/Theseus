using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>A note an earlier version went back with, and whether the passage it is about still reads the same.</summary>
public sealed class EarlierNoteViewModel : ObservableObject
{
    private bool? _isStillThere;

    /// <summary>Creates the note's row.</summary>
    public EarlierNoteViewModel(PassageNote note, Action<PassageNote> goTo)
    {
        Note = note ?? throw new ArgumentNullException(nameof(note));
        GoToCommand = new Command(_ => goTo(note));
    }

    /// <summary>The note as it was sent.</summary>
    public PassageNote Note { get; }

    /// <summary>The passage it is about.</summary>
    public string Passage => Note.Passage;

    /// <summary>Whether the document still has its passage, or null until it is drawn.</summary>
    public bool? IsStillThere
    {
        get => _isStillThere;
        set
        {
            if (Set(ref _isStillThere, value))
            {
                Raise(nameof(Standing));
            }
        }
    }

    /// <summary>How the passage stands in this version.</summary>
    public string Standing => _isStillThere switch
    {
        true => "Still reads the same",
        false => "Changed",
        null => string.Empty,
    };

    /// <summary>Shows its passage, or the heading it was under when its words are gone.</summary>
    public Command GoToCommand { get; }
}
