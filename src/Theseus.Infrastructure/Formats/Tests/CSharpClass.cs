using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Formats.Tests;

/// <summary>A class of parsed C#, by the names through which a test runs what is in it.</summary>
internal sealed class CSharpClass(TypeDeclarationSyntax type)
{
    private const string EveryTestIn = "every test in ";

    /// <summary>Whether it is an attribute, whose members run for each test it is put on.</summary>
    public bool IsAttribute => type.Identifier.Text.EndsWith("Attribute", StringComparison.Ordinal);

    /// <summary>What leads from it to other code: its base classes, and, when it sets up a namespace, that namespace to it.</summary>
    public IEnumerable<SharedPiece> Pieces
    {
        get
        {
            yield return new SharedPiece(type.Identifier.Text, Bases, []);

            if (NamesOn(type).Contains("SetUpFixture"))
            {
                yield return new SharedPiece(EveryTestIn + Namespaces(type)[^1], new HashSet<string> { type.Identifier.Text }, []);
            }
        }
    }

    /// <summary>The names by which a test in it runs code without calling it: what it is built on, the attributes on both, and its namespaces.</summary>
    public IEnumerable<string> NamesRoundATest(MethodDeclarationSyntax test) =>
    [
        .. Bases, .. NamesOn(type), .. NamesOn(test), .. Namespaces(type).Select(name => EveryTestIn + name),
        .. type.Modifiers.Any(SyntaxKind.PartialKeyword) ? [type.Identifier.Text] : Array.Empty<string>(),
    ];

    private HashSet<string> Bases => type.BaseList is { } list ? [.. Names(list)] : [];

    private static IEnumerable<string> Names(SyntaxNode node) => node.DescendantTokens().Where(token => token.IsKind(SyntaxKind.IdentifierToken)).Select(token => token.Text);

    private static HashSet<string> NamesOn(MemberDeclarationSyntax member) =>
        [.. member.AttributeLists.SelectMany(list => list.Attributes).SelectMany(attribute => Names(attribute.Name).SelectMany(name => new[] { name, $"{name}Attribute" }))];

    // From the one that holds every test, whose name is empty, to its own.
    private static List<string> Namespaces(SyntaxNode node)
    {
        List<string> all = [string.Empty];

        foreach (string part in node.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().SelectMany(space => space.Name.ToString().Split('.')))
        {
            all.Add(all[^1].Length == 0 ? part : $"{all[^1]}.{part}");
        }

        return all;
    }
}
