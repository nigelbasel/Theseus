using Theseus.Infrastructure.Formats.Projects;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Tests.Projects;

/// <summary>A project's plan as text, changed as the store changes it.</summary>
public sealed class PlanText(string name, string text)
{
    /// <summary>The text after a change.</summary>
    public string After(Action<Project> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        Project project = new ProjectMarkdownImport(name, text).As(new ProjectId("test"));
        change(project);

        return new ProjectMarkdown(new ProjectStates()).Render(project.State);
    }
}
