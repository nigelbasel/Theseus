namespace Theseus.Model.Projects;

/// <summary>A word, a symbol or a string of source code.</summary>
/// <param name="Text">It as written, without any line break.</param>
/// <param name="IsSpaced">Whether white space or a comment stands before it.</param>
public readonly record struct CodePiece(string Text, bool IsSpaced);
