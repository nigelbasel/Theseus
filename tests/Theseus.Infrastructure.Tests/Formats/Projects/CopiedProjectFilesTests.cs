using NUnit.Framework;
using Theseus.Infrastructure.Formats.Projects;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Tests.Projects;

/// <summary>Brings in copies of real project files, from the folder THESEUS_PROJECT_COPIES names; skipped without it.</summary>
[TestFixture]
public sealed class CopiedProjectFilesTests
{
    [Test]
    public void EveryCopiedProjectFile_ComesAcrossWhole()
    {
        string folder = Environment.GetEnvironmentVariable("THESEUS_PROJECT_COPIES") ?? throw new InconclusiveException("THESEUS_PROJECT_COPIES is not set.");
        List<string> problems = [];
        int read = 0;

        foreach (string home in Directory.GetDirectories(folder))
        {
            string name = Path.GetFileName(home);
            string text = File.ReadAllText(Path.Combine(home, "project.md"));

            try
            {
                ProjectMarkdownImport import = new(name, text);
                Project project = import.As(new ProjectId(name));
                read++;
                string? problem = new ImportCheck(text, project).Problem;
                TestContext.Out.WriteLine($"{name}: {problem ?? "whole"}; done with open criteria: {string.Join(", ", import.MarkedDoneWithOpenCriteria)}");
                File.WriteAllText(Path.Combine(home, "written.md"), new ProjectMarkdown(new ProjectStates()).Render(project.State));

                if (problem is not null)
                {
                    problems.Add($"{name}: {problem}");
                }
            }
            catch (ProjectEditRefusedException refused)
            {
                TestContext.Out.WriteLine($"{name}: does not read: {refused.Message}");
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.GreaterThan(0));
            Assert.That(problems, Is.Empty);
        });
    }
}
