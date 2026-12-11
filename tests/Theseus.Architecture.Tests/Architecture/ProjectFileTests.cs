namespace Theseus.Tests.Architecture;

/// <summary>A project's plan is read from Theseus's own store; its project file is opened only to bring it in or write it out.</summary>
public sealed class ProjectFileTests
{
    private static readonly string[] Openers = ["ProjectFileExport.cs", "ProjectFileImport.cs", "ProjectIntake.cs", "StoredProjects.cs"];

    [Test]
    public void OnlyTheImportAndTheExport_OpenAProjectFile()
    {
        List<string> opening =
        [
            .. Directory.EnumerateFiles(Path.Combine(new SourceTree().Root, "src"), "*.cs", SearchOption.AllDirectories)
                .Where(path => !Openers.Contains(Path.GetFileName(path)))
                .Where(path => File.ReadAllText(path) is { } text && text.Contains("ProjectFile.FileName", StringComparison.Ordinal)
                               && (text.Contains("File.Read", StringComparison.Ordinal) || text.Contains("File.Open", StringComparison.Ordinal))),
        ];

        Assert.That(opening, Is.Empty, "A project is read through IProjectReadings");
    }
}
