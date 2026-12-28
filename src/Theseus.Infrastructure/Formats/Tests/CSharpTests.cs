using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Formats.Tests;

/// <summary>Tests written in C# with NUnit, xUnit or MSTest, with plain, fluent or mock assertions, read by the C# compiler's own parser.</summary>
public sealed class CSharpTests : ITestLanguage
{
    private const string ErrorDirective = "CS1029";

    /// <inheritdoc />
    public bool Writes(string path) => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public WrittenTests Read(string source)
    {
        SyntaxNode file = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview)).GetRoot();

        if (file.GetDiagnostics().FirstOrDefault(found => found.Severity == DiagnosticSeverity.Error && found.Id != ErrorDirective) is { } error)
        {
            return new WrittenTests($"line {error.Location.GetLineSpan().StartLinePosition.Line + 1}: {error.GetMessage(CultureInfo.InvariantCulture)}");
        }

        List<CSharpTest> tests = [.. file.DescendantNodes().OfType<MethodDeclarationSyntax>().Select(method => new CSharpTest(method)).Where(method => method.IsTest)];
        HashSet<MethodDeclarationSyntax> methods = [.. tests.Select(test => test.Method)];

        return new WrittenTests([.. tests.Select(test => test.Written())],
            new CSharpAssertions(file).Of(IsShared))
        {
            SharedStops = [.. new CSharpStops(file).Places.Where(IsShared).Select(GroupOf)],
            Conditional = new CSharpConditions(file).Of(tests),
        };

        bool IsShared(SyntaxNode node) => !node.Ancestors().OfType<MethodDeclarationSyntax>().Any(methods.Contains);
    }

    private static string GroupOf(SyntaxNode node) => string.Join('.', node.Ancestors().OfType<TypeDeclarationSyntax>().Reverse().Select(type => type.Identifier.Text));
}
