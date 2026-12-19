using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Theseus.App.Services;
using Theseus.Model.Diagnostics;
using Theseus.Tests.Architecture;

namespace Theseus.Tests.Copying;

/// <summary>
/// A copy the clipboard refuses, as it does while another program holds it open, is said and logged, never thrown. Shown
/// through a stand-in clipboard that fails as a held one does: no test reaches the desktop's clipboard.
/// </summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[NonParallelizable]
public sealed partial class ClipboardTextTests
{
    private const int CantOpen = unchecked((int)0x800401D0);
    private string _logs = null!;

    internal static ClipboardText Held() => new(_ => throw new COMException("OpenClipboard Failed (CLIPBRD_E_CANT_OPEN)", CantOpen));

    [SetUp]
    public void SetUp()
    {
        _logs = Path.Combine(Path.GetTempPath(), "theseus-clipboard-" + Guid.NewGuid().ToString("N"));
        TheseusLog.Start(_logs);
    }

    [TearDown]
    public void TearDown()
    {
        TheseusLog.Stop();
        Directory.Delete(_logs, recursive: true);
    }

    [Test]
    public void ACopy_WhileTheClipboardIsHeld_SaysItWasNotCopied_AndLogsAWarning_WithoutThrowing()
    {
        bool copied = true;

        Assert.DoesNotThrow(() => copied = Held().TryCopy("refused"));
        TheseusLog.Stop();
        string[] lines = File.ReadAllLines(Directory.GetFiles(_logs).Single());

        Assert.Multiple(() =>
        {
            Assert.That(copied, Is.False);
            Assert.That(lines.Count(line => line.Contains("[Warning]", StringComparison.Ordinal)
                && line.Contains("The clipboard would not take the text", StringComparison.Ordinal)), Is.EqualTo(1));
            Assert.That(string.Join('\n', lines), Does.Contain("CLIPBRD_E_CANT_OPEN"));
        });
    }

    [Test]
    public void ACopy_TheClipboardTakes_IsPutThere()
    {
        List<string> put = [];

        Assert.That(new ClipboardText(put.Add).TryCopy("taken"), Is.True);
        Assert.That(put, Is.EqualTo(new[] { "taken" }));
    }

    [Test]
    public void NoOtherTest_ReachesTheDesktopsClipboard()
    {
        SourceTree source = new();
        IEnumerable<string> offenders = source.TestProjects
            .SelectMany(project => Directory.EnumerateFiles(project, "*.cs", SearchOption.AllDirectories))
            .Where(file => !Generated().IsMatch(file) && Path.GetFileName(file) != nameof(ClipboardTextTests) + ".cs")
            .Where(file => DesktopClipboard().IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(source.Root, file));

        Assert.That(offenders, Is.Empty, "give the code under test a stand-in ClipboardText instead");
    }

    [GeneratedRegex(@"\bClipboardText\.Desktop\b|\bClipboard\.(?:SetText|GetText|SetDataObject|GetDataObject|ContainsText|Clear|Flush)\b")]
    private static partial Regex DesktopClipboard();

    [GeneratedRegex(@"[\\/](?:bin|obj)[\\/]")]
    private static partial Regex Generated();
}
