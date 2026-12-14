using Theseus.Model.Method;

namespace Theseus.Infrastructure.Persistence.Method;

/// <summary>Reads one file of a method folder from disk.</summary>
public sealed class MethodFolderText : IMethodText
{
    /// <inheritdoc />
    public string? Read(string folder, string path)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(path);

        string full = Path.Combine(folder, path.Replace('/', Path.DirectorySeparatorChar));

        try
        {
            return File.Exists(full) ? File.ReadAllText(full) : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
