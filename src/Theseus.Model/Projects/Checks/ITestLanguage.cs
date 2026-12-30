namespace Theseus.Model.Projects;

/// <summary>A language whose tests Theseus reads.</summary>
public interface ITestLanguage
{
    /// <summary>Whether a file is in it, by its name.</summary>
    bool Writes(string path);

    /// <summary>The tests in a file.</summary>
    WrittenTests Read(string source);
}
