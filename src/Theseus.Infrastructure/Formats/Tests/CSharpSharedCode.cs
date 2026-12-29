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

    /// <summary>Reads it.</summary>
    /// <param name="file">The file.</param>
    /// <param name="tests">The methods in it that are tests, which are not shared.</param>
    public CSharpSharedCode(SyntaxNode file, IReadOnlySet<MethodDeclarationSyntax> tests)
    {
        _members = [.. file.DescendantNodes().OfType<MemberDeclarationSyntax>()
            .Where(member => member is BaseMethodDeclarationSyntax or BasePropertyDeclarationSyntax or BaseFieldDeclarationSyntax && !tests.Contains(member))
            .Select(member => (member, new SharedPiece(NameOf(member), CallsIn(member), new CSharpStops(member).Keys) { RunElsewhereBy = IsSetUp(member) ? TypeOf(member) : NameOf(member) }))];
        _code = new SharedCode([.. _members.Select(each => each.Piece)]);
    }

    /// <summary>Each part of it by name, once every test has been asked for.</summary>
    public IReadOnlyList<WrittenHelper> Helpers => _code.Helpers;

    /// <summary>The places where it may leave out a test in another file, by the name such a test runs it by.</summary>
    public ILookup<string, string> StopsElsewhere => _code.StopsElsewhere;

    /// <summary>What a test runs of it.</summary>
    public SharedReach ReachedBy(MethodDeclarationSyntax test)
    {
        HashSet<string> types = [];
        HashSet<string> allBases = [];
        Queue<TypeDeclarationSyntax> next = new(test.Ancestors().OfType<TypeDeclarationSyntax>().Take(1));

        while (next.TryDequeue(out TypeDeclarationSyntax? type))
        {
            if (types.Add(type.Identifier.Text))
            {
                HashSet<string> bases = type.BaseList is { } list ? WordsIn(list) : [];
                allBases.UnionWith(bases);

                foreach (TypeDeclarationSyntax other in type.SyntaxTree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()
                             .Where(other => bases.Contains(other.Identifier.Text)))
                {
                    next.Enqueue(other);
                }
            }
        }

        SharedReach reach = _code.ReachedBy(CallsIn(test),
            [.. _members.Where(each => IsSetUp(each.Member) && types.Contains(TypeOf(each.Member))).Select(each => each.Piece)]);

        return reach with { Names = reach.Names.Concat(allBases).ToHashSet() };
    }

    // A name asked of another object, as in page.Open(), is not the Open of the class it is written in.
    private static HashSet<string> CallsIn(MemberDeclarationSyntax member)
    {
        HashSet<string> own = [.. member.Ancestors().OfType<TypeDeclarationSyntax>().Take(1).SelectMany(type => type.Members).OfType<MethodDeclarationSyntax>().Select(method => method.Identifier.Text)];
        HashSet<string> types = [.. member.SyntaxTree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>().Select(type => type.Identifier.Text)];
        SyntaxNode code = member is MethodDeclarationSyntax method ? (SyntaxNode?)method.Body ?? method.ExpressionBody ?? (SyntaxNode)method : member;

        return [.. code.DescendantTokens().Where(token => token.IsKind(SyntaxKind.IdentifierToken) && token.Parent is not (VariableDeclaratorSyntax or ParameterSyntax))
            .Select(token => own.Contains(token.Text) && IsAskedOfAnother(token.Parent, types) ? $".{token.Text}" : token.Text)];
    }

    private static bool IsAskedOfAnother(SyntaxNode? name, IReadOnlySet<string> types) => name?.Parent switch
    {
        MemberAccessExpressionSyntax access => access.Name == name && access.Expression is not (ThisExpressionSyntax or BaseExpressionSyntax)
            && !(access.Expression is IdentifierNameSyntax on && types.Contains(on.Identifier.Text)),
        MemberBindingExpressionSyntax => true,
        _ => false,
    };

    private static HashSet<string> WordsIn(SyntaxNode node) => [.. node.DescendantTokens().Where(token => token.IsKind(SyntaxKind.IdentifierToken)).Select(token => token.Text)];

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
