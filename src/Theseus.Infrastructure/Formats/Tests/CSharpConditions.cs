using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Theseus.Infrastructure.Formats.Tests;

/// <summary>The #if conditions of parsed C#. Which of them hold depends on the build, so what they switch off is not known.</summary>
internal sealed class CSharpConditions(SyntaxNode file)
{
    private readonly IReadOnlyList<SyntaxTrivia> _directives = [.. file.DescendantTrivia().Where(IsConditional)];

    /// <summary>
    /// The conditions, the code they leave out, and the tests, attributes and assertions under them, in the order of the file, so that
    /// whatever moves from under one condition to another shows.
    /// </summary>
    public string Of(IReadOnlyList<CSharpTest> tests) => string.Join('\n', InOrder(
        [
            .. _directives.Select(directive => (directive.SpanStart, TextOf(directive))),
            .. file.DescendantTrivia().Where(trivia => trivia.IsKind(SyntaxKind.DisabledTextTrivia)).Select(trivia => (trivia.SpanStart, trivia.ToString())),
            .. tests.Where(test => IsUnderAny(test.Method)).Select(test => (test.Method.SpanStart, test.Name)),
            .. new CSharpAssertions(file).Expressions.Where(IsUnderAny).Select(assertion => (assertion.SpanStart, "an assertion")),
            .. file.DescendantNodes().OfType<AttributeSyntax>().Where(IsUnderAny).Select(attribute => (attribute.SpanStart, attribute.NormalizeWhitespace().ToString())),
        ]));

    private static IEnumerable<string> InOrder(IEnumerable<(int At, string Text)> pieces) => pieces.OrderBy(piece => piece.At).Select(piece => piece.Text);

    private static bool IsConditional(SyntaxTrivia trivia) =>
        trivia.Kind() is SyntaxKind.IfDirectiveTrivia or SyntaxKind.ElifDirectiveTrivia or SyntaxKind.ElseDirectiveTrivia or SyntaxKind.EndIfDirectiveTrivia;

    private bool IsUnderAny(SyntaxNode node) =>
        Before(node, SyntaxKind.IfDirectiveTrivia) > Before(node, SyntaxKind.EndIfDirectiveTrivia) || _directives.Any(directive => node.Span.Contains(directive.Span));

    private int Before(SyntaxNode node, SyntaxKind kind) => _directives.Count(directive => directive.SpanStart < node.SpanStart && directive.IsKind(kind));

    private static string TextOf(SyntaxTrivia directive) =>
        string.Join(' ', directive.GetStructure()?.DescendantTokens().Where(token => !token.IsKind(SyntaxKind.EndOfDirectiveToken)).Select(token => token.Text) ?? []);
}
