namespace Theseus.Model.Method;

/// <summary>Reads one file of a method folder.</summary>
public interface IMethodText
{
    /// <summary>The text of <paramref name="path"/>, such as <c>method/coding-rules.md</c>, under <paramref name="folder"/>; null when it is not there.</summary>
    string? Read(string folder, string path);
}
