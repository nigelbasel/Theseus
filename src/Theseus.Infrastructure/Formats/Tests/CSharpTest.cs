using System.Collections.Frozen;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Formats.Tests;

/// <summary>A method of parsed C# that may be a test.</summary>
internal sealed class CSharpTest(MethodDeclarationSyntax method)
{
    /// <summary>The method.</summary>
    public MethodDeclarationSyntax Method => method;

    /// <summary>Whether a test runner runs it.</summary>
    public bool IsTest => On(method).Any(attribute => NameOf(attribute) is var name && (name is "Test" or "TestCase" or "TestCaseSource" or "TestMethod" or "DataTestMethod"
        || name.EndsWith("Fact", StringComparison.Ordinal) || name.EndsWith("Theory", StringComparison.Ordinal)));

    /// <summary>The rows of data it runs on.</summary>
    public IEnumerable<AttributeSyntax> Rows => On(method).Where(IsRow);

    /// <summary>Its name, with those of the types it is in.</summary>
    public string Name => string.Join('.', Types.Reverse().Select(type => type.Identifier.Text).Append(method.Identifier.Text));

    /// <summary>The test, to be compared.</summary>
    public WrittenTest Written()
    {
        SyntaxNode body = (SyntaxNode?)method.Body ?? method.ExpressionBody ?? (SyntaxNode)method;
        CSharpAssertions assertions = new(body);

        return new WrittenTest(Name,
            [.. Rows.Select(Row), .. assertions.Of(_ => true)],
            Types.SelectMany(On).Concat(On(method)).Any(attribute => !IsRow(attribute) && Skips(attribute)) || assertions.Stops.Any(IsAlwaysReached),
            new CSharpText(body, NoneApart).Code.Key)
        {
            SkippedParts = [.. Rows.Where(Skips).Select(row => Row(row).Key), .. assertions.Stops.Where(stop => !IsAlwaysReached(stop)).Select(_ => "a stop")],
        };
    }

    private static IReadOnlySet<SyntaxNode> NoneApart => FrozenSet<SyntaxNode>.Empty;

    private bool IsAlwaysReached(InvocationExpressionSyntax stop) => stop.Parent == method.ExpressionBody || (stop.Parent is ExpressionStatementSyntax said && said.Parent == method.Body);

    private IEnumerable<TypeDeclarationSyntax> Types => method.Ancestors().OfType<TypeDeclarationSyntax>();

    private static IEnumerable<AttributeSyntax> On(MemberDeclarationSyntax member) => member.AttributeLists.SelectMany(list => list.Attributes);

    private static bool IsRow(AttributeSyntax attribute) => NameOf(attribute) is "TestCase" or "InlineData" or "DataRow";

    private static bool Skips(AttributeSyntax attribute) => NameOf(attribute) is "Ignore" or "Explicit"
        || Arguments(attribute).Any(argument => SaysItIsSkipped(argument) && !argument.Expression.IsKind(SyntaxKind.FalseLiteralExpression));

    // Skipping a row is found as a skip, so the row itself reads as it did.
    private static TestAssertion Row(AttributeSyntax attribute)
    {
        AttributeSyntax row = attribute.RemoveNodes(Arguments(attribute).Where(argument => SaysItIsSkipped(argument) || Named(argument) == "Reason"), SyntaxRemoveOptions.KeepNoTrivia) ?? attribute;

        return new TestAssertion(new CSharpText(SyntaxFactory.AttributeList([row]), NoneApart).Code);
    }

    private static IEnumerable<AttributeArgumentSyntax> Arguments(AttributeSyntax attribute) => attribute.ArgumentList?.Arguments ?? [];

    private static bool SaysItIsSkipped(AttributeArgumentSyntax argument) => Named(argument) is "Skip" or "Ignore" or "IgnoreReason" or "Explicit" or "IgnoreMessage";

    private static string? Named(AttributeArgumentSyntax argument) => argument.NameEquals?.Name.Identifier.Text;

    private static string NameOf(AttributeSyntax attribute)
    {
        string name = attribute.Name.DescendantNodesAndSelf().OfType<SimpleNameSyntax>().First(each => each.Parent is not TypeArgumentListSyntax
            && (attribute.Name is not QualifiedNameSyntax qualified || each == qualified.Right)).Identifier.Text;

        return name.EndsWith("Attribute", StringComparison.Ordinal) ? name[..^"Attribute".Length] : name;
    }
}
