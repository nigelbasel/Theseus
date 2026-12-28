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

    /// <summary>Each call by which a test that runs this leaves itself out.</summary>
    public IEnumerable<InvocationExpressionSyntax> Stops => Calls.Where(call => IsOnAssert(call) && NameOf(call) is "Ignore" or "Inconclusive" or "Skip");

    private IEnumerable<InvocationExpressionSyntax> Calls => within.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>();

    private static bool Asserts(InvocationExpressionSyntax call) => IsOnAssert(call)
        ? !NameOf(call).StartsWith("Multiple", StringComparison.Ordinal) && NameOf(call) is not ("EnterMultipleScope" or "Ignore" or "Inconclusive" or "Skip")
        : IsHelper(call) || (call.Expression is MemberAccessExpressionSyntax or MemberBindingExpressionSyntax && IsFluent(NameOf(call)));

    // A method of the tests' own, such as AssertNothingWrong(window).
    private static bool IsHelper(InvocationExpressionSyntax call) => NameOf(call).StartsWith("Assert", StringComparison.Ordinal);

    private static bool IsFluent(string name) => name == "MustNotHaveHappened"
        || new[] { "Should", "Verify", "Received", "DidNotReceive", "MustHaveHappened" }.Any(start => name.StartsWith(start, StringComparison.Ordinal));

    private static bool IsOnAssert(InvocationExpressionSyntax call) => call.Expression is MemberAccessExpressionSyntax { Expression: var on }
        && (on as SimpleNameSyntax ?? (on as MemberAccessExpressionSyntax)?.Name)?.Identifier.Text.EndsWith("Assert", StringComparison.Ordinal) == true;

    private static string NameOf(InvocationExpressionSyntax call) => call.Expression switch
    {
        MemberAccessExpressionSyntax member => member.Name.Identifier.Text,
        MemberBindingExpressionSyntax member => member.Name.Identifier.Text,
        SimpleNameSyntax name => name.Identifier.Text,
        _ => string.Empty,
    };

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
