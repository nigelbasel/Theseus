using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Theseus.Infrastructure.Formats.Tests;

/// <summary>A call in parsed C#, by its names.</summary>
internal sealed class CSharpCall(InvocationExpressionSyntax call)
{
    /// <summary>The name of the method called.</summary>
    public string Name => call.Expression switch
    {
        MemberAccessExpressionSyntax member => member.Name.Identifier.Text,
        MemberBindingExpressionSyntax member => member.Name.Identifier.Text,
        SimpleNameSyntax name => name.Identifier.Text,
        _ => string.Empty,
    };

    /// <summary>The last name of what it is called on, or empty when that is no name.</summary>
    public string On => call.Expression is MemberAccessExpressionSyntax { Expression: var on }
        ? (on as SimpleNameSyntax ?? (on as MemberAccessExpressionSyntax)?.Name)?.Identifier.Text ?? string.Empty
        : string.Empty;

    /// <summary>Whether it is called on an assertion class, such as Assert or CollectionAssert.</summary>
    public bool IsOnAssert => On.EndsWith("Assert", StringComparison.Ordinal);
}
