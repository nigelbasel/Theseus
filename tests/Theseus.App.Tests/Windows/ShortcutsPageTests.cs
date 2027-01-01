using System.Xml.Linq;
using Theseus.Tests.Conventions;

namespace Theseus.Tests.Windows;

/// <summary>The help's shortcuts page lists every command of the menu bar, under its menu.</summary>
[TestFixture]
public class ShortcutsPageTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static readonly Lazy<string> Page = new(() =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(LooseXaml.SourceFile())!, "..", "docs", "shortcuts.md")).ReplaceLineEndings("\n"));

    private static IEnumerable<XElement> Menus() =>
        XDocument.Load(LooseXaml.SourceFile("MainWindow.xaml")).Descendants(Presentation + "Menu").Single().Elements(Presentation + "MenuItem");

    private static string Label(XElement item) => ((string?)item.Attribute("Header") ?? string.Empty).Replace("_", string.Empty, StringComparison.Ordinal);

    private static string Section(string menu)
    {
        int start = Page.Value.IndexOf($"\n### {menu} (", StringComparison.Ordinal);

        Assert.That(start, Is.GreaterThanOrEqualTo(0), menu);

        int end = Page.Value.IndexOf("\n##", start + 4, StringComparison.Ordinal);

        return end < 0 ? Page.Value[start..] : Page.Value[start..end];
    }

    // A row may list several items, such as "Headless: Tab, Headless, Project default; Output…", or say more of one after a colon.
    private static HashSet<string> Items(string section) =>
        [.. section.Split('\n').Where(line => line.StartsWith('|')).Select(line => line.Split('|')[1])
            .SelectMany(cell => cell.Split([",", ";", ":", ">", " or "], StringSplitOptions.None).Append(cell)).Select(item => item.Trim())];

    [Test]
    public void EveryMenuBarCommand_IsOnThePage_UnderItsMenu()
    {
        List<string> missing = [];

        foreach (XElement menu in Menus())
        {
            string section = Section(Label(menu));
            missing.AddRange(menu.Descendants(Presentation + "MenuItem").Select(Label)
                .Where(label => label.Length > 0 && !label.StartsWith('{') && !Items(section).Contains(label))
                .Select(label => $"{Label(menu)} > {label}"));
        }

        Assert.That(missing, Is.Empty);
    }

    [Test]
    public void TheTimeWindowsExportKeys_AreItsOwn()
    {
        Assert.That(Page.Value, Does.Contain("| Time | Alt+E, then E, V, S or I | Export ▾"));
        Assert.That(Page.Value, Does.Not.Contain("shares Alt+E"));
    }
}
