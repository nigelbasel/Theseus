using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Formats.Tests;

/// <summary>The assertions in parsed C#.</summary>
internal sealed class CSharpAssertions(SyntaxNode within)
{
    /// <summary>Each whole expression that asserts, in order.</summary>
    public IReadOnlyList<ExpressionSyntax> Expressions =>
        [.. Calls.Where(Asserts).Select(Whole).Distinct().OrderBy(each => each.SpanStart).ThenByDescending(each => each.Span.Length)];

    /// <summary>What each asserts, in order. One inside another is an assertion of its own, and no part of that other.</summary>
    /// <param name="counts">Which of the expressions that assert count.</param>
    public IReadOnlyList<TestAssertion> Of(Func<ExpressionSyntax, bool> counts)
    {
        IReadOnlyList<ExpressionSyntax> all = Expressions;
        HashSet<SyntaxNode> apart = [.. all];

        return [.. all.Where(counts).Select(each => new TestAssertion(new CSharpText(each, apart).Code))];
    }

    private IEnumerable<InvocationExpressionSyntax> Calls => within.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>();

    private static bool Asserts(InvocationExpressionSyntax call)
    {
        CSharpCall named = new(call);

        return named.IsOnAssert
            ? !named.Name.StartsWith("Multiple", StringComparison.Ordinal)
              && named.Name is not ("EnterMultipleScope" or "Ignore" or "Inconclusive" or "Skip" or "SkipWhen" or "SkipUnless")
            : IsHelper(named.Name) || (call.Expression is MemberAccessExpressionSyntax or MemberBindingExpressionSyntax && IsFluent(named.Name));
    }

    // A method of the tests' own, such as AssertNothingWrong(window), and not one that only starts so, such as AssertionsIn(text).
    private static bool IsHelper(string name) => name.StartsWith("Assert", StringComparison.Ordinal) && !name.Skip("Assert".Length).Take(1).Any(char.IsLower);

    private static bool IsFluent(string name) => name == "MustNotHaveHappened"
        || new[] { "Should", "Verify", "Received", "DidNotReceive", "MustHaveHappened" }.Any(start => name.StartsWith(start, StringComparison.Ordinal));

    // The rest of the chain a call is in is part of what it asserts.
    private static ExpressionSyntax Whole(ExpressionSyntax call)
    {
        ExpressionSyntax whole = call;

        while (whole.Parent is MemberAccessExpressionSyntax or InvocationExpressionSyntax or ConditionalAccessExpressionSyntax or AwaitExpressionSyntax
               or ElementAccessExpressionSyntax or ParenthesizedExpressionSyntax or PostfixUnaryExpressionSyntax)
        {
            whole = (ExpressionSyntax)whole.Parent;
        }

        return whole;
    }
}
