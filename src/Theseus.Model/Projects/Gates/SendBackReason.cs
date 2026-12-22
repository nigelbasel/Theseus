namespace Theseus.Model.Projects;

/// <summary>Why a document goes back: what the owner typed, exactly, then each note under the passage it is about.</summary>
/// <param name="Typed">What they typed, which may be nothing when there are notes.</param>
/// <param name="Notes">Their notes.</param>
public sealed record SendBackReason(string Typed, IReadOnlyList<PassageNote> Notes)
{
    /// <summary>Whether there is nothing to send.</summary>
    public bool IsEmpty => string.IsNullOrWhiteSpace(Typed) && Notes.Count == 0;

    /// <summary>The whole reason, as its writer is given it.</summary>
    public string Text => string.Join($"{Environment.NewLine}{Environment.NewLine}",
        Notes.Select(note => note.Quoted).Prepend(Typed).Where(part => !string.IsNullOrWhiteSpace(part)));
}
