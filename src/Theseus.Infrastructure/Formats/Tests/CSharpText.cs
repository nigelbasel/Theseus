using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Formats.Tests;

/// <summary>Parsed C# as text to compare: its layout does not count, what its strings say does.</summary>
/// <param name="node">The code.</param>
/// <param name="apart">Nodes whose text is left out where they are within it.</param>
internal sealed class CSharpText(SyntaxNode node, IReadOnlySet<SyntaxNode> apart)
{
    /// <summary>The text.</summary>
    public CodeText Code => new(Pieces());

    private IEnumerable<CodePiece> Pieces()
    {
        bool isSpaced = false;

        foreach (SyntaxToken token in node.DescendantTokens(within => within == node || !apart.Contains(within)))
        {
            yield return new CodePiece(TextOf(token).Replace("\r", string.Empty, StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal),
                isSpaced || token.LeadingTrivia.FullSpan.Length > 0);
            isSpaced = token.TrailingTrivia.FullSpan.Length > 0;
        }
    }

    // How far a raw string over several lines is indented is layout, which the parser has taken out of its value.
    private static string TextOf(SyntaxToken token) => token.Kind() switch
    {
        SyntaxKind.MultiLineRawStringLiteralToken or SyntaxKind.Utf8MultiLineRawStringLiteralToken => $"\"\"\"{token.ValueText}\"\"\"",
        SyntaxKind.InterpolatedMultiLineRawStringStartToken => token.Text.TrimEnd(),
        SyntaxKind.InterpolatedRawStringEndToken => token.Text.TrimStart(),
        SyntaxKind.InterpolatedStringTextToken when token.Parent?.Parent is InterpolatedStringExpressionSyntax whole
            && whole.StringStartToken.IsKind(SyntaxKind.InterpolatedMultiLineRawStringStartToken) => token.ValueText,
        _ => token.Text,
    };
}
