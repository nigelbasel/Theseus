using System.IO;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

internal sealed class ScenarioFolder(string folder, Action<Exception> unreadable)
{
    public DateTimeOffset? LastWrittenUtc()
    {
        try
        {
            return Directory.Exists(folder)
                ? Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                    .Where(IsScenario)
                    .Select(file => (DateTimeOffset?)new DateTimeOffset(File.GetLastWriteTimeUtc(file), TimeSpan.Zero))
                    .Max()
                : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            unreadable(exception);

            return null;
        }
    }

    private bool IsScenario(string file)
    {
        string top = Path.GetRelativePath(folder, file).Split(Path.DirectorySeparatorChar)[0];

        return !string.Equals(top, VerifierCard.ResultsFolder, StringComparison.OrdinalIgnoreCase)
               && !string.Equals(top, ".git", StringComparison.OrdinalIgnoreCase);
    }
}
