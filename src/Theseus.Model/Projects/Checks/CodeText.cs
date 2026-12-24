using System.Text;

namespace Theseus.Model.Projects;

/// <summary>A piece of code without its comments, with the spaces in its strings as they were written.</summary>
public sealed class CodeText
{
    /// <summary>Joins its pieces, in order.</summary>
    public CodeText(IEnumerable<CodePiece> pieces)
    {
        ArgumentNullException.ThrowIfNull(pieces);

        StringBuilder line = new();
        StringBuilder key = new();

        foreach (CodePiece piece in pieces.Where(piece => piece.Text.Length > 0))
        {
            if (piece.IsSpaced && line.Length > 0)
            {
                // A chain broken before or after a dot reads as it does on one line.
                if (line[^1] != '.' && piece.Text[0] != '.')
                {
                    line.Append(' ');
                }

                if (IsOfAWord(key[^1]) && IsOfAWord(piece.Text[0]))
                {
                    key.Append(' ');
                }
            }

            line.Append(piece.Text);
            key.Append(piece.Text);
        }

        OneLine = line.ToString();
        Key = key.ToString();
    }

    /// <summary>The code on one line.</summary>
    public string OneLine { get; }

    /// <summary>The code however it is laid out, by which it is known to be the same.</summary>
    public string Key { get; }

    private static bool IsOfAWord(char character) => char.IsLetterOrDigit(character) || character == '_';
}
