using System.Xml.Linq;
using Theseus.Tests.Conventions;

namespace Theseus.Tests.Windows;

/// <summary>
/// In Duties and in Time each access key reaches one control, and Time's exports are one button's menu, with the actions on
/// the ticked rows together after it.
/// </summary>
[TestFixture]
public class AccessKeyRepairTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement Root(string file) => XDocument.Load(LooseXaml.SourceFile(file)).Root!;

    private static XElement Named(XElement root, string name) => root.Descendants().Single(element => (string?)element.Attribute(Xaml + "Name") == name);

    private static List<(char Key, string Label)> Keys(XElement root) =>
        [.. root.Descendants()
            .Where(element => !element.Ancestors(Presentation + "ContextMenu").Any())
            .SelectMany(element => new[] { element.Attribute("Text"), element.Attribute("Content") })
            .Select(attribute => attribute?.Value)
            .OfType<string>()
            .Where(text => !text.StartsWith('{') && text.Contains('_', StringComparison.Ordinal))
            .Select(text => (char.ToUpperInvariant(text[text.IndexOf('_', StringComparison.Ordinal) + 1]), text))];

    [TestCase("DutiesWindow.xaml")]
    [TestCase("TimeWindow.xaml")]
    public void EachAccessKey_ReachesOneControl(string file)
    {
        List<(char Key, string Label)> keys = Keys(Root(file));

        Assert.That(keys, Is.Not.Empty);
        Assert.That(keys.GroupBy(each => each.Key).Where(group => group.Count() > 1).Select(group => string.Join(", ", group.Select(each => each.Label))), Is.Empty);
    }

    [Test]
    public void InDuties_AltEIsEdit_AndAltLIsClear()
    {
        Assert.That(Keys(Root("DutiesWindow.xaml")), Is.SupersetOf(new[] { ('E', "_Edit…"), ('L', "C_lear") }));
    }

    [Test]
    public void TimesExports_AreOneButtonsMenu()
    {
        XElement export = Named(Root("TimeWindow.xaml"), "ExportButton");

        Assert.That(export.Elements(Presentation + "AccessText").Select(text => (string?)text.Attribute("Text")), Is.EqualTo(new[] { "_Export ▾" }));
        Assert.That(export.Descendants(Presentation + "MenuItem").Select(item => ((string?)item.Attribute("Header"), (string?)item.Attribute("Command") ?? (string?)item.Attribute("IsChecked"))),
            Is.EqualTo(new[]
            {
                ("Export to _Excel", "{Binding ExportExcelCommand}"), ("Export CS_V", "{Binding ExportCsvCommand}"),
                ("Export _selected", "{Binding ExportSelectedCommand}"), ("Every _interval in Excel", "{Binding EveryInterval}"),
            }));
    }

    [Test]
    public void TimesActionsOnTheTickedRows_FollowTheExports_Together()
    {
        IEnumerable<string?> bar = Named(Root("TimeWindow.xaml"), "CommandBar").Elements().Select(element => (string?)element.Attribute(Xaml + "Name"));

        Assert.That(bar, Is.EqualTo(new[] { "RefreshButton", "ExportButton", "CopyButton", "ColumnsButton", "ShowIntervalsButton", "OpenCardButton", "CopyWorklogButton" }));
    }

    [Test]
    public void CtrlE_StillExportsToExcel()
    {
        Assert.That(Root("TimeWindow.xaml").Descendants(Presentation + "KeyBinding").Select(key => ((string?)key.Attribute("Key"), (string?)key.Attribute("Modifiers"), (string?)key.Attribute("Command"))),
            Does.Contain(("E", "Control", "{Binding ExportExcelCommand}")));
    }
}
