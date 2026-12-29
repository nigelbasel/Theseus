using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Formats.Tests;

/// <summary>What the tests of parsed C# share: their set-up, and the members they call.</summary>
internal sealed class CSharpSharedCode
{
    private static readonly string[] SetUpAttributes =
        ["SetUp", "OneTimeSetUp", "TearDown", "OneTimeTearDown", "TestInitialize", "ClassInitialize", "AssemblyInitialize", "TestCleanup", "ClassCleanup"];

    private readonly List<(MemberDeclarationSyntax Member, SharedPiece Piece)> _members;
    private readonly SharedCode _code;
    private readonly HashSet<string> _types;
    private readonly List<TypeDeclarationSyntax> _classes;

    /// <summary>Reads it.</summary>
    /// <param name="file">The file.</param>
    /// <param name="tests">The methods in it that are tests, which are not shared.</param>
    public CSharpSharedCode(SyntaxNode file, IReadOnlySet<MethodDeclarationSyntax> tests)
    {
        _classes = [.. file.DescendantNodes().OfType<TypeDeclarationSyntax>()];
        _types = [.. _classes.Select(type => type.Identifier.Text)];
        _members = [.. file.DescendantNodes().OfType<MemberDeclarationSyntax>()
            .Where(member => member is BaseMethodDeclarationSyntax or BasePropertyDeclarationSyntax or BaseFieldDeclarationSyntax && !tests.Contains(member))
            .Select(member => (member, new SharedPiece(NameOf(member), CallsIn(member), new CSharpStops(member).Keys) { RunElsewhereBy = IsRunWithItsClass(member) ? TypeOf(member) : NameOf(member) }))];
        _code = new SharedCode([.. _members.Select(each => each.Piece)]);
    }

    /// <summary>Each part of it by name, once every test has been asked for.</summary>
    public IReadOnlyList<WrittenHelper> Helpers => _code.Helpers;

    /// <summary>Each piece of it, and what leads to it from its classes.</summary>
    public IReadOnlyList<SharedPiece> Pieces => [.. _members.Select(each => each.Piece), .. _classes.SelectMany(type => new CSharpClass(type).Pieces)];

    /// <summary>What a test runs of it.</summary>
    public SharedReach ReachedBy(MethodDeclarationSyntax test)
    {
        HashSet<string> types = [];
        Queue<TypeDeclarationSyntax> next = new(test.Ancestors().OfType<TypeDeclarationSyntax>().Take(1));

        while (next.TryDequeue(out TypeDeclarationSyntax? type))
        {
            if (types.Add(type.Identifier.Text))
            {
                HashSet<string> bases = type.BaseList is { } list ? WordsIn(list) : [];

                foreach (TypeDeclarationSyntax other in _classes.Where(other => bases.Contains(other.Identifier.Text)))
                {
                    next.Enqueue(other);
                }
            }
        }

        SharedReach reach = _code.ReachedBy(CallsIn(test),
            [.. _members.Where(each => IsSetUp(each.Member) && types.Contains(TypeOf(each.Member))).Select(each => each.Piece)]);

        return reach with { Names = reach.Names.Concat(test.Ancestors().OfType<TypeDeclarationSyntax>().Take(1).SelectMany(type => new CSharpClass(type).NamesRoundATest(test))).ToHashSet() };
    }

    // A name asked of another object, as in page.Open(), is not the Open of the class it is written in.
    private HashSet<string> CallsIn(MemberDeclarationSyntax member)
    {
        HashSet<string> own = [.. member.Ancestors().OfType<TypeDeclarationSyntax>().Take(1).SelectMany(type => type.Members).OfType<MethodDeclarationSyntax>().Select(method => method.Identifier.Text)];
        SyntaxNode code = member is MethodDeclarationSyntax method ? (SyntaxNode?)method.Body ?? method.ExpressionBody ?? (SyntaxNode)method : member;

        return [.. code.DescendantTokens().Where(token => token.IsKind(SyntaxKind.IdentifierToken) && token.Parent is not (VariableDeclaratorSyntax or ParameterSyntax))
            .Select(token => own.Contains(token.Text) && IsAskedOfAnother(token.Parent) ? $".{token.Text}" : token.Text)];
    }

    private bool IsAskedOfAnother(SyntaxNode? name) => name?.Parent switch
    {
        MemberAccessExpressionSyntax access => access.Name == name && access.Expression is not (ThisExpressionSyntax or BaseExpressionSyntax)
            && !(access.Expression is IdentifierNameSyntax on && _types.Contains(on.Identifier.Text)),
        MemberBindingExpressionSyntax => true,
        _ => false,
    };

    private static HashSet<string> WordsIn(SyntaxNode node) => [.. node.DescendantTokens().Where(token => token.IsKind(SyntaxKind.IdentifierToken)).Select(token => token.Text)];

    private static bool IsRunWithItsClass(MemberDeclarationSyntax member) =>
        IsSetUp(member) || member.Ancestors().OfType<TypeDeclarationSyntax>().Take(1).Any(type => new CSharpClass(type).IsAttribute);

    private static bool IsSetUp(MemberDeclarationSyntax member) => member is ConstructorDeclarationSyntax or BaseFieldDeclarationSyntax
        || (member is MethodDeclarationSyntax method && (method.Identifier.Text == "InitializeAsync" || method.AttributeLists.SelectMany(list => list.Attributes)
            .Any(attribute => WordsIn(attribute.Name).Any(word => SetUpAttributes.Any(name => word == name || word == name + "Attribute")))));

    private static string NameOf(MemberDeclarationSyntax member) => member switch
    {
        MethodDeclarationSyntax method => method.Identifier.Text,
        PropertyDeclarationSyntax property => property.Identifier.Text,
        _ => TypeOf(member),
    };

    private static string TypeOf(MemberDeclarationSyntax member) => member.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault()?.Identifier.Text ?? string.Empty;
}
