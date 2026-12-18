using Theseus.App.ViewModels;
using Theseus.Model.Projects;

namespace Theseus.Tests.Projects;

/// <summary>
/// The project's title edited in Project properties (1.1e AC 12a): written to the file's <c># </c> line, refused with the
/// reason in the dialog when the file changed underneath or the title is empty; the file's path read only, saying why.
/// </summary>
[TestFixture]
public class ProjectTitleTests
{
    [Test]
    public void TheDialog_WritesAChangedTitleAtOk_AndKeepsARefusalShown()
    {
        List<string> written = new List<string>();
        string? refusal = "theseus: project.md's title is now \"X\", not \"Theseus bootstrap\": it changed since this was opened";
        ProjectPropertiesViewModel properties = new ProjectPropertiesViewModel("theseus", "Theseus bootstrap", "#2F7D32", @"<root>\theseus\project.md")
        {
            WriteTitle = title =>
            {
                written.Add(title);

                return refusal;
            },
        };

        Assert.That(properties.Apply(), Is.True, "an unchanged title writes nothing");
        Assert.That(written, Is.Empty);

        properties.Title = "Theseus";

        Assert.That(properties.Apply(), Is.False);
        Assert.That((properties.HasError, properties.Error), Is.EqualTo((true, refusal)));

        refusal = null;

        Assert.That(properties.Apply(), Is.True);
        Assert.That(written, Is.EqualTo(new[] { "Theseus", "Theseus" }));
    }

    [Test]
    public void TheDialog_RefusesAnEmptyTitle_WithoutWriting_AndTyping_ClearsTheRefusal()
    {
        int written = 0;
        ProjectPropertiesViewModel properties = new ProjectPropertiesViewModel("theseus", "Theseus bootstrap", "#2F7D32", @"<root>\theseus\project.md")
        {
            WriteTitle = _ =>
            {
                written++;

                return null;
            },
        };

        properties.Title = " ";

        Assert.That((properties.Apply(), properties.Error, written), Is.EqualTo((false, "A project needs a title.", 0)));

        properties.Title = "Theseus";

        Assert.That(properties.HasError, Is.False);
        Assert.That(properties.FileToolTip, Does.Contain("Read only"));
    }
}
