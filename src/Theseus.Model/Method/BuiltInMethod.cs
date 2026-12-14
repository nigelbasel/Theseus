using System.Reflection;

namespace Theseus.Model.Method;

/// <summary>The method files this build carries, from the repo's <c>method/</c>, for when no method is installed.</summary>
public sealed class BuiltInMethod
{
    private const string Prefix = "Theseus.Model.BuiltIn/";

    /// <summary>The built-in text of <paramref name="path"/>, such as <c>method/coding-rules.md</c>.</summary>
    public string Read(string path)
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Prefix + path)
                           ?? throw new InvalidOperationException($"The method's {path} is not built into this Theseus");
        using StreamReader reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }
}
