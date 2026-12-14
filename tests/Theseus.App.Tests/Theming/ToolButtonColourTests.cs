using System.Windows.Media;

namespace Theseus.Tests.Theming;

[TestFixture]
public class ToolButtonColourTests
{
    private const double Noticeable = 1.1;

    [TestCase("StateColours.Light.xaml", "#f3f3f3")]
    [TestCase("StateColours.Dark.xaml", "#202020")]
    public void AToolButton_LooksDifferentUnderThePointer_AndDifferentAgainWhenPressed(string theme, string window)
    {
        Dictionary<string, Color> colours = ThemeFiles.Colours(theme);
        Color rest = ThemeFiles.Parse(window);
        Color hover = ThemeFiles.Over(colours["ToolHoverBrush"], rest);
        Color pressed = ThemeFiles.Over(colours["ToolPressedBrush"], rest);

        Assert.Multiple(() =>
        {
            Assert.That(ThemeFiles.Contrast(hover, rest), Is.GreaterThan(Noticeable), "hover");
            Assert.That(ThemeFiles.Contrast(pressed, rest), Is.GreaterThan(Noticeable), "pressed");
            Assert.That(ThemeFiles.Contrast(pressed, hover), Is.GreaterThan(Noticeable), "pressed beside hover");
        });
    }

    [Test]
    public void ToolButtons_TakeThoseColours()
    {
        Assert.That(ThemeFiles.Text("Interactive.xaml"), Does.Contain("ToolHoverBrush").And.Contain("ToolPressedBrush")
            .And.Not.Contain("ControlFillColorSecondaryBrush"));
    }
}
