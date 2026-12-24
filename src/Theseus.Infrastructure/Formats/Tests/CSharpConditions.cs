using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Theseus.Infrastructure.Formats.Tests;

/// <summary>The #if conditions of parsed C#. Which of them hold depends on the build, so what they switch off is not known.</summary>
internal sealed class CSharpConditions(SyntaxNode file)
{
    private readonly IReadOnlyList<SyntaxTrivia> _directives = [.. file.DescendantTrivia().Where(IsConditional)];

    /// <summary>The conditions each test and assertion is under, the code left out, and every condition in the file.</summary>
    public string Of(IReadOnlyList<CSharpTest> tests) => string.Join('\n',
        tests.Select(test => (On: Round(test.Method), test.Name)).Where(each => each.On.Length > 0).Select(each => $"{each.On} {each.Name}")
            .Concat(new CSharpAssertions(file).Expressions.Select(Round).Where(on => on.Length > 0))
            .Concat(file.DescendantTrivia().Where(trivia => trivia.IsKind(SyntaxKind.DisabledTextTrivia)).Select(trivia => trivia.ToString()))
            .Concat(_directives.Select(TextOf)));

    private static bool IsConditional(SyntaxTrivia trivia) =>
        trivia.Kind() is SyntaxKind.IfDirectiveTrivia or SyntaxKind.ElifDirectiveTrivia or SyntaxKind.ElseDirectiveTrivia or SyntaxKind.EndIfDirectiveTrivia;

    // The branches open where a node starts, then every directive within it.
    private string Round(SyntaxNode node)
    {
        List<string> open = [];

        foreach (SyntaxTrivia directive in _directives.TakeWhile(directive => directive.SpanStart < node.SpanStart))
        {
            string text = TextOf(directive);

            if (directive.IsKind(SyntaxKind.IfDirectiveTrivia))
            {
                open.Add(text);
            }
            else if (directive.IsKind(SyntaxKind.EndIfDirectiveTrivia))
            {
                open.RemoveAt(open.Count - 1);
            }
            else
            {
                open[^1] += text;
            }
        }

        return string.Concat(open.Concat(_directives.Where(directive => node.Span.Contains(directive.Span)).Select(TextOf)));
    }

    private static string TextOf(SyntaxTrivia directive) =>
        string.Join(' ', directive.GetStructure()?.DescendantTokens().Where(token => !token.IsKind(SyntaxKind.EndOfDirectiveToken)).Select(token => token.Text) ?? []);
}
