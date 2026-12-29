using System.Collections.Frozen;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Theseus.Infrastructure.Formats.Tests;

/// <summary>The places in parsed C# by which a test that runs them leaves itself out.</summary>
internal sealed class CSharpStops(SyntaxNode within)
{
    /// <summary>Each of them once, by its code and the condition round it.</summary>
    public IReadOnlyList<string> Keys => [.. Places.Select(KeyOf).Distinct()];

    private IReadOnlyList<SyntaxNode> Places => [.. within.DescendantNodesAndSelf().Where(node => IsUnconditional(node) || IsConditional(node))];

    /// <summary>Whether one of them is a statement of the body itself, so that every run stops there.</summary>
    public bool AreAlwaysReached => Places.Where(IsUnconditional).Any(place =>
        place.Parent == within || (place.Parent is ExpressionStatementSyntax said && said.Parent == within) || (place == within && place is ExpressionSyntax));

    private string KeyOf(SyntaxNode place) =>
        place.Ancestors().TakeWhile(around => around != within.Parent).OfType<IfStatementSyntax>().FirstOrDefault() is { } around
            ? $"if ({TextOf(around.Condition)}) {TextOf(place)}"
            : TextOf(place);

    private static string TextOf(SyntaxNode node) => new CSharpText(node, FrozenSet<SyntaxNode>.Empty).Code.Key;

    private static bool IsUnconditional(SyntaxNode node) => node switch
    {
        InvocationExpressionSyntax call => new CSharpCall(call) is { IsOnAssert: true, Name: "Ignore" or "Inconclusive" or "Skip" },
        ThrowStatementSyntax thrown => IsSkip(thrown.Expression),
        ThrowExpressionSyntax thrown => IsSkip(thrown.Expression),
        _ => false,
    };

    private static bool IsConditional(SyntaxNode node) => node is InvocationExpressionSyntax call
        && new CSharpCall(call) is { IsOnAssert: true, Name: "SkipWhen" or "SkipUnless" } or { On: "Assume", Name: "That" } or { On: "Skip", Name: "If" or "IfNot" };

    private static bool IsSkip(ExpressionSyntax? thrown) => thrown is ObjectCreationExpressionSyntax made
        && made.Type.ToString().Split('.')[^1] is "IgnoreException" or "InconclusiveException" or "SkipException" or "AssertInconclusiveException";
}
