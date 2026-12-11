using NUnit.Framework;
using Theseus.Infrastructure.Formats.Projects;
using Theseus.Infrastructure.Persistence.Migrations;
using Theseus.Infrastructure.Persistence.Projects;
using Theseus.Model.Persistence;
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
                File.WriteAllText(Path.Combine(home, "written.md"),
                    new ExportedProjectFile(new ProjectMarkdown(new ProjectStates()).Render(project.State)).For(project.Id));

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

    [Test]
    public void EveryCopiedProject_MovesIntoTheStore_AndReadsFromIt()
    {
        string folder = Environment.GetEnvironmentVariable("THESEUS_PROJECT_COPIES") ?? throw new InconclusiveException("THESEUS_PROJECT_COPIES is not set.");
        string temporary = Directory.CreateTempSubdirectory("theseus-move").FullName;

        try
        {
            string projects = Path.Combine(temporary, "homes");
            string data = Path.Combine(temporary, "data");

            foreach (string home in Directory.GetDirectories(folder))
            {
                string copy = Directory.CreateDirectory(Path.Combine(projects, Path.GetFileName(home))).FullName;
                File.Copy(Path.Combine(home, ProjectFile.FileName), Path.Combine(copy, ProjectFile.FileName));
            }

            Dictionary<string, ProjectFileReading> before = Directory.GetDirectories(projects)
                .ToDictionary(home => home, home => ProjectFileReader.Read(Path.GetFileName(home), File.ReadAllText(Path.Combine(home, ProjectFile.FileName))));
            ProjectDocumentRepository repository = new(new DataFiles(data), new StoreHealth());
            string copies = Path.Combine(data, "projects");
            ProjectIntake intake = new(repository, new ProjectFileImport(copies, () => DateTimeOffset.UnixEpoch));

            foreach (string line in new ProjectsIntoStore(intake).Move(projects))
            {
                TestContext.Out.WriteLine(Path.GetFileName(line));
            }

            StoredProjects stored = new(repository, intake, new ProjectFileExport(copies, () => DateTimeOffset.UnixEpoch), () => DateTimeOffset.UnixEpoch);

            foreach (ProjectFileReading after in stored.ReadAll(projects))
            {
                ProjectFileReading was = before[after.Folder!];
                Assert.That(after.IsReadable, Is.EqualTo(was.IsReadable), after.Describe);

                foreach (ProjectObjective objective in after.File?.Objectives ?? [])
                {
                    ProjectObjective old = was.File!.Objectives.Single(each => each.Number == objective.Number);

                    if (old.State != objective.State)
                    {
                        TestContext.Out.WriteLine($"{after.Name} {objective.Number}: {old.State} -> {objective.State}");
                    }
                }
            }

            string[] first = [.. Directory.GetFiles(projects, "*", SearchOption.AllDirectories).Select(File.ReadAllText)];
            stored.ReadAll(projects);
            Assert.That(Directory.GetFiles(projects, "*", SearchOption.AllDirectories).Select(File.ReadAllText), Is.EqualTo(first), "a second read changes nothing");
            Assert.That(Directory.GetFiles(copies, "*.outside-*"), Is.Empty);
        }
        finally
        {
            Directory.Delete(temporary, recursive: true);
        }
    }
}
