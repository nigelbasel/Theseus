using System.Text.RegularExpressions;
using Theseus.App.Services;
using Theseus.Tests.Architecture;
using Theseus.Tests.Conventions;

namespace Theseus.Tests.Copying;

/// <summary>
/// Copy tests use a stand-in clipboard, so another program holding the desktop's clipboard cannot fail them.
/// </summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[NonParallelizable]
public sealed partial class ClipboardHeldElsewhereTests
{
    [Test]
    public void TheBannerCopyTest_Passes_WhileAnotherProcessHoldsTheClipboard()
    {
        using ClipboardHeldElsewhere held = new();

        new BannerTests().PressingCopy_PutsTheBannersWholeText_OnTheClipboard();

        Assert.That(ClipboardText.TryCopy("still held"), Is.False, "the clipboard was held for the whole copy test");
    }

    [Test]
    public void ARealCopy_WhileAnotherProcessHoldsTheClipboard_SaysItWasNotCopied_RatherThanThrowing()
    {
        using ClipboardHeldElsewhere held = new();

        Assert.That(ClipboardText.TryCopy("refused"), Is.False);
    }

    [Test]
    public void NoOtherTest_ReachesTheDesktopsClipboard()
    {
        SourceTree source = new();
        IEnumerable<string> offenders = source.TestProjects
            .SelectMany(project => Directory.EnumerateFiles(project, "*.cs", SearchOption.AllDirectories))
            .Where(file => !Generated().IsMatch(file) && Path.GetFileName(file) != nameof(ClipboardHeldElsewhereTests) + ".cs")
            .Where(file => RealClipboard().IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(source.Root, file));

        Assert.That(offenders, Is.Empty, "give the code under test a stand-in clipboard instead");
    }

    [GeneratedRegex(@"\bClipboardText\.TryCopy\b|\bClipboard\.(?:SetText|GetText|SetDataObject|GetDataObject|ContainsText|Clear|Flush)\b")]
    private static partial Regex RealClipboard();

    [GeneratedRegex(@"[\\/](?:bin|obj)[\\/]")]
    private static partial Regex Generated();
}
