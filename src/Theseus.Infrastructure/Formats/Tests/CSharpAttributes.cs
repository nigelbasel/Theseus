using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Theseus.Infrastructure.Formats.Tests;

/// <summary>The attributes on a class or a member of parsed C#.</summary>
internal sealed class CSharpAttributes(MemberDeclarationSyntax member)
{
    private const string Ending = "Attribute";

    /// <summary>The name of each, with and without the word Attribute.</summary>
    public IReadOnlySet<string> Names => member.AttributeLists.SelectMany(list => list.Attributes)
        .SelectMany(attribute => attribute.Name.DescendantNodesAndSelf().OfType<SimpleNameSyntax>())
        .Select(name => name.Identifier.Text.EndsWith(Ending, StringComparison.Ordinal) ? name.Identifier.Text[..^Ending.Length] : name.Identifier.Text)
        .SelectMany(name => new[] { name, name + Ending }).ToHashSet();
}
